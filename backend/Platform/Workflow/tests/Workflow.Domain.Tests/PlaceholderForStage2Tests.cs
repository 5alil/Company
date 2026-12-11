using System.Reflection;

namespace Workflow.Domain.Tests;

/// <summary>
/// Placeholder. The domain project is empty until the definitions and rules arrive (docs/WORKFLOW-PLAN.md §12.2,
/// stage 2). The test fails as soon as the project holds a public type, so it cannot be forgotten: delete this file
/// with the first real domain test.
/// </summary>
public class PlaceholderForStage2Tests
{
    [Fact]
    public void Stage_2_replaces_this_placeholder_with_the_first_domain_test()
    {
        var types = Assembly.Load("Workflow.Domain").GetExportedTypes();

        Assert.True(
            types.Length == 0,
            $"Workflow.Domain has types now ({string.Join(", ", types.Select(t => t.Name))}): delete this placeholder and test them here.");
    }
}
