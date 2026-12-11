using System.Text.Json;
using BB.Application.Messaging;
using BB.Domain;
using Workflow.Application.Cases;
using Workflow.Application.Configuration;
using Workflow.Application.Models;
using Workflow.Application.Ports;
using Workflow.Contracts;
using Workflow.Contracts.Events;
using Workflow.Domain;
using Workflow.Domain.Data;
using Workflow.Domain.Definitions;
using Workflow.Domain.Definitions.Model;
using Workflow.Domain.Definitions.Validation;
using Workflow.Domain.Engine;

namespace Workflow.Application.Features;

/// <summary>Import, read, validate and publish definitions.</summary>
public sealed class DefinitionService(IWorkflowStore store, CaseRunner runner, IOutbox outbox, WorkflowOptions options)
{
    public async Task<IReadOnlyList<DefinitionDto>> ListAsync(CancellationToken cancellationToken) =>
        [.. (await store.ListDefinitionsAsync(cancellationToken)).Select(DefinitionDto.Of)];

    public async Task<Result<DefinitionDetailDto>> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        var definition = await store.FindDefinitionAsync(id, cancellationToken);
        return definition is null ? WorkflowErrors.Definition.NotFound : await DetailAsync(definition, cancellationToken);
    }

    /// <summary>Stores a document as a new draft version of its key.</summary>
    public async Task<Result<DefinitionDetailDto>> ImportAsync(string documentJson, string? scope, Guid? by, CancellationToken cancellationToken)
    {
        var parsed = DefinitionParser.Parse(documentJson);
        if (!parsed.IsSuccess)
        {
            return Invalid(parsed.Findings);
        }

        scope ??= Definition.DefaultScope;
        if (scope != Definition.DefaultScope && !DefinitionFormats.IsScope(scope))
        {
            return WorkflowErrors.Definition.Invalid with { Field = "scope", Message = "The scope is not valid." };
        }

        var document = parsed.Document;
        var owner = await store.OwnerOfKeyAsync(document.Key, cancellationToken);
        if (owner is not null && owner != document.Owner)
        {
            return WorkflowErrors.Definition.OwnerMismatch;
        }

        var newest = await store.FindNewestDefinitionAsync(document.Key, scope, cancellationToken);
        var hash = DefinitionHash.Of(document);
        var live = await store.FindLiveDefinitionAsync(document.Key, scope, cancellationToken);
        if (live?.DocumentHash == hash)
        {
            return await DetailAsync(live, cancellationToken);
        }

        if (newest is { Status: DefinitionStatus.Draft } && newest.DocumentHash == hash)
        {
            return await DetailAsync(newest, cancellationToken);
        }

        var definition = Definition.Draft(document, scope, (newest?.Version ?? 0) + 1, by, runner.Now);
        store.Add(definition);
        await runner.SaveAsync(cancellationToken);
        return await DetailAsync(definition, cancellationToken);
    }

    /// <summary>Publishes a draft that passes every rule; the version that was live for the key is retired.</summary>
    public async Task<Result<DefinitionDto>> PublishAsync(Guid id, Guid? by, CancellationToken cancellationToken)
    {
        var definition = await store.FindDefinitionAsync(id, cancellationToken);
        if (definition is null)
        {
            return WorkflowErrors.Definition.NotFound;
        }

        if (definition.Status != DefinitionStatus.Draft)
        {
            return WorkflowErrors.Definition.NotDraft;
        }

        var errors = (await FindingsAsync(definition, cancellationToken)).Where(finding => finding.IsError).ToList();
        if (errors.Count > 0)
        {
            return Result.Failure<DefinitionDto>([.. Invalid(errors).Errors]);
        }

        var now = runner.Now;
        var live = await store.FindLiveDefinitionAsync(definition.Key, definition.Scope, cancellationToken);
        if (live is not null)
        {
            live.Retire(now);
            outbox.Enqueue(WorkflowTopics.Definitions, live.Key, new DefinitionRetired(live.Id, live.Key, live.Scope, live.Version, now));
        }
        definition.Publish(by, now);
        outbox.Enqueue(WorkflowTopics.Definitions, definition.Key, new DefinitionPublished(definition.Id, definition.Key, definition.Scope, definition.Version, now));
        await runner.SaveAsync(cancellationToken);
        return DefinitionDto.Of(definition);
    }

    private async Task<DefinitionDetailDto> DetailAsync(Definition definition, CancellationToken cancellationToken)
    {
        using var document = JsonDocument.Parse(definition.Document);
        var findings = await FindingsAsync(definition, cancellationToken);
        return new DefinitionDetailDto(
            DefinitionDto.Of(definition),
            document.RootElement.Clone(),
            [.. findings.Select(finding => new FindingDto(finding.Code, finding.Severity.ToString(), finding.Path, finding.Message))]);
    }

    private async Task<IReadOnlyList<ValidationFinding>> FindingsAsync(Definition definition, CancellationToken cancellationToken)
    {
        var parsed = DefinitionParser.Parse(definition.Document);
        if (!parsed.IsSuccess)
        {
            return parsed.Findings;
        }

        var catalog = new ValidationCatalog
        {
            Calendars = (await store.ListCalendarsAsync(cancellationToken)).Select(calendar => new CatalogCalendar(calendar.Owner, calendar.Code)).ToValueList(),
            Settings = (await store.ListSettingsAsync(cancellationToken))
                .Select(setting => new CatalogSetting(setting.Owner, setting.Key, setting.Scope, DataValue.Parse(setting.Value)))
                .ToValueList(),
            PublishedDefinitionKeys = (await store.PublishedKeysAsync(cancellationToken)).ToValueList(),
            MaxAutomaticSteps = options.Engine.MaxAutomaticSteps,
            ChainAnalysisBudget = options.Definitions.ChainAnalysisBudget,
            ChainWarningSteps = options.Definitions.ChainWarningSteps,
        };
        var findings = DefinitionValidator.Validate(parsed.Document, catalog).Findings.ToList();
        for (var index = 0; index < parsed.Document.Steps.Count; index++)
        {
            if (parsed.Document.Steps[index].Call is not { EffectiveVersion.Number: { } version } call)
            {
                continue;
            }

            var target = await store.FindDefinitionVersionAsync(call.Definition, definition.Scope, version, cancellationToken);
            if ((target is null || target.Status == DefinitionStatus.Draft) && definition.Scope != Definition.DefaultScope)
            {
                target = await store.FindDefinitionVersionAsync(call.Definition, Definition.DefaultScope, version, cancellationToken);
            }

            if (target is null || target.Status == DefinitionStatus.Draft)
            {
                findings.Add(ValidationFinding.Error(ValidationCodes.WF014, DefinitionPath.Root.Property("steps").Index(index).Property("call").Property("version"),
                    $"Version {version} of '{call.Definition}' has never been published at this scope."));
            }
        }

        return [.. findings, .. EngineSupport.Check(parsed.Document)];
    }

    private static Result<DefinitionDetailDto> Invalid(IEnumerable<ValidationFinding> findings) => Result.Failure<DefinitionDetailDto>(
        [.. findings.Select(finding => WorkflowErrors.Definition.Invalid with { Field = finding.Path, Message = $"{finding.Code}: {finding.Message}" })]);
}
