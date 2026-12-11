using BB.Domain;
using Workflow.Application.Models;
using Workflow.Application.Ports;
using Workflow.Domain;

namespace Workflow.Application.Features;

/// <summary>What an operator, or a scheduler outside the service, does: see the background rounds and start one.</summary>
public sealed class OperationsService(IBackgroundRounds rounds)
{
    public IReadOnlyList<RoundDto> Rounds() =>
        [.. rounds.Rounds.Select(round => new RoundDto(round.Name, round.EverySeconds, round.Summary))];

    /// <summary>Runs one round now, on this pod, whoever else runs it at the same moment.</summary>
    public async Task<Result<RoundRunDto>> RunRoundAsync(string name, CancellationToken cancellationToken)
    {
        if (await rounds.RunAsync(name, cancellationToken) is { } handled)
        {
            return new RoundRunDto(name, handled);
        }

        return WorkflowErrors.Round.NotFound;
    }
}
