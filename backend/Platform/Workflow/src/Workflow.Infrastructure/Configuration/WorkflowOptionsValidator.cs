using Microsoft.Extensions.Options;
using Workflow.Application.Configuration;

namespace Workflow.Infrastructure.Configuration;

/// <summary>Wrong <c>Workflow</c> settings stop the service at start, each named with its key (<c>ValidateOnStart</c>).</summary>
internal sealed class WorkflowOptionsValidator : IValidateOptions<WorkflowOptions>
{
    public ValidateOptionsResult Validate(string? name, WorkflowOptions options)
    {
        var failures = options.Validate();
        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }
}
