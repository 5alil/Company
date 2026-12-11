using System.Text.Json;
using BB.Application.Messaging;
using BB.Domain;
using BB.Messaging;
using BB.Messaging.Inbox;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Workflow.Application.Cases;
using Workflow.Application.Features;
using Workflow.Application.Models;
using Workflow.Application.Ports;
using Workflow.Contracts;
using Workflow.Contracts.Commands;
using Workflow.Contracts.Events;
using Workflow.Domain;
using Workflow.Infrastructure.Persistence;

namespace Workflow.Infrastructure.Messaging;

/// <summary>
/// The Kafka door of the service: client systems send commands on <see cref="WorkflowTopics.Commands"/>. Each is
/// applied once (the platform inbox), in one transaction with its events; a refusal is answered with
/// <see cref="CommandRejected"/> instead of an exception, so a bad command never blocks its partition.
/// </summary>
internal sealed class WorkflowCommandsConsumer(
    IServiceScopeFactory scopeFactory,
    IOptions<KafkaOptions> options,
    TimeProvider timeProvider,
    ILogger<WorkflowCommandsConsumer> logger)
    : KafkaInboxConsumer<WorkflowDbContext>(scopeFactory, options, timeProvider, logger)
{
    private readonly TimeProvider _time = timeProvider;

    protected override string Topic => WorkflowTopics.Commands;

    protected override async Task<bool> HandleAsync(string eventType, string payload, IServiceProvider services, CancellationToken cancellationToken)
    {
        // The base class saves once, together with the inbox row.
        services.GetRequiredService<CaseRunner>().DeferSave = true;
        var cases = services.GetRequiredService<CaseService>();
        var jobs = services.GetRequiredService<JobService>();
        switch (eventType)
        {
            case nameof(StartCase):
            {
                var command = Read<StartCase>(payload);
                var result = await cases.StartAsync(
                    new StartCaseInput(command.DefinitionKey, command.BusinessKey, command.Scope, command.Version, command.VariablesJson, command.ActingUserId, command.Client),
                    cancellationToken);
                Answer(services, result, command.CommandId, eventType, command.CommandKey, command.Client);
                return true;
            }

            case nameof(CancelCase):
            {
                var command = Read<CancelCase>(payload);
                var id = await CaseIdAsync(cases, command.CaseId, command.DefinitionKey, command.Scope, command.BusinessKey, cancellationToken);
                var result = id is { } caseId
                    ? await cases.CancelAsync(caseId, command.Reason, command.ActingUserId, command.Client, cancellationToken)
                    : Result.Failure(WorkflowErrors.Case.NotFound);
                Answer(services, result, command.CommandId, eventType, command.CommandKey, command.Client);
                return true;
            }

            case nameof(UpdateCaseVariables):
            {
                var command = Read<UpdateCaseVariables>(payload);
                var id = await CaseIdAsync(cases, command.CaseId, command.DefinitionKey, command.Scope, command.BusinessKey, cancellationToken);
                var result = id is { } caseId
                    ? await cases.SetVariablesAsync(caseId, command.VariablesJson, command.ActingUserId, command.Client, cancellationToken)
                    : Result.Failure(WorkflowErrors.Case.NotFound);
                Answer(services, result, command.CommandId, eventType, command.CommandKey, command.Client);
                return true;
            }

            case nameof(CompleteJob):
            {
                var command = Read<CompleteJob>(payload);
                Answer(services, await jobs.CompleteAsync(command.JobId, command.ResultJson, command.Client, cancellationToken),
                    command.CommandId, eventType, command.CommandKey, command.Client);
                return true;
            }

            case nameof(FailJob):
            {
                var command = Read<FailJob>(payload);
                Answer(services, await jobs.FailAsync(
                        command.JobId,
                        new JobFailure(command.ErrorCode, command.Message, command.Retry, command.Attempt > 0 ? command.Attempt : null),
                        command.Client,
                        cancellationToken),
                    command.CommandId, eventType, command.CommandKey, command.Client);
                return true;
            }

            case nameof(DeliverMessage):
            {
                var command = Read<DeliverMessage>(payload);
                var input = new MessageInput(
                    command.MessageId, command.Name, command.CaseId, command.DefinitionKey, command.BusinessKey, command.Scope, command.PayloadJson, command.ActingUserId, command.Client);
                Answer(services, await services.GetRequiredService<MessageService>().DeliverAsync(input, cancellationToken),
                    command.CommandId, eventType, command.CommandKey, command.Client);
                return true;
            }

            case nameof(UpsertPerson):
            {
                var command = Read<UpsertPerson>(payload);
                var person = new PersonRecord(
                    command.Client,
                    command.Subject,
                    command.DisplayName,
                    [.. (command.Groups ?? []).Select(group => (group.Code, group.Scope))],
                    [.. (command.Managers ?? []).Select(manager => (manager.Relation, manager.Subject))]);
                Answer(services, await services.GetRequiredService<DirectoryService>().UpsertAsync(person, cancellationToken),
                    command.CommandId, eventType, command.CommandKey, command.Client);
                return true;
            }

            default:
                return false;
        }
    }

    private static T Read<T>(string payload) =>
        JsonSerializer.Deserialize<T>(payload, MessageHeaders.JsonOptions) ?? throw new JsonException($"Empty {typeof(T).Name} payload.");

    private static async Task<Guid?> CaseIdAsync(CaseService cases, Guid? caseId, string? definitionKey, string? scope, string? businessKey, CancellationToken cancellationToken) =>
        caseId ?? (definitionKey is not null && businessKey is not null
            ? await cases.FindOpenAsync(definitionKey, scope, businessKey, cancellationToken)
            : null);

    /// <summary>A refused command is answered on the cases topic, under the command's own key.</summary>
    private void Answer(IServiceProvider services, Result result, Guid commandId, string commandType, string commandKey, string client)
    {
        if (result.IsSuccess)
        {
            return;
        }

        var codes = result.Errors.Select(error => error.Code).Distinct(StringComparer.Ordinal).ToArray();
        services.GetRequiredService<IOutbox>().Enqueue(
            WorkflowTopics.Cases,
            commandKey,
            new CommandRejected(commandId, commandType, commandKey, client, codes, _time.GetUtcNow().UtcDateTime));
    }
}
