using Workflow.Application.Configuration;

namespace Workflow.Application.Tests;

/// <summary>
/// The <c>Workflow</c> settings: the defaults are the ones of docs/WORKFLOW-PLAN.md §6.7, and a wrong value is named
/// with its key so the service can refuse to start with a message an operator can act on.
/// </summary>
public class WorkflowOptionsTests
{
    [Fact]
    public void Defaults_are_the_values_of_the_plan()
    {
        var options = new WorkflowOptions();

        Assert.Equal(32, options.Engine.MaxAutomaticSteps);
        Assert.Equal(3, options.Engine.CommandRetries);
        Assert.True(options.Workers.Enabled);
        Assert.Equal(5, options.Workers.TimerPollSeconds);
        Assert.Equal(50, options.Workers.TimerBatch);
        Assert.Equal(60, options.Workers.LeaseSeconds);
        Assert.Equal(5, options.Workers.MaxTimerAttempts);
        Assert.Equal(300, options.Jobs.DefaultLeaseSeconds);
        Assert.Equal(3, options.Jobs.DefaultRetries);
        Assert.Equal("PT30M", options.Jobs.DefaultTimeout);
        Assert.Equal(15, options.Distribution.PassSeconds);
        Assert.Equal(10, options.Definitions.CacheMinutes);
        Assert.Equal(3650, options.Retention.HistoryDays);
        Assert.Equal(14, options.Retention.MessagingDays);
        Assert.Equal(90, options.Retention.IncidentDays);
        Assert.Equal("P7D", options.Messages.KeepFor);
    }

    [Fact]
    public void The_defaults_are_valid() => Assert.Empty(new WorkflowOptions().Validate());

    [Fact]
    public void Durations_are_read_as_ISO_8601()
    {
        var options = new WorkflowOptions();
        options.Messages.KeepFor = "P1DT12H";

        Assert.Equal(TimeSpan.FromMinutes(30), options.Jobs.GetDefaultTimeout());
        Assert.Equal(TimeSpan.FromHours(36), options.Messages.GetKeepFor());
    }

    [Theory]
    [InlineData("Workflow:Engine:MaxAutomaticSteps")]
    [InlineData("Workflow:Engine:CommandRetries")]
    [InlineData("Workflow:Workers:TimerPollSeconds")]
    [InlineData("Workflow:Workers:TimerBatch")]
    [InlineData("Workflow:Workers:LeaseSeconds")]
    [InlineData("Workflow:Workers:MaxTimerAttempts")]
    [InlineData("Workflow:Jobs:DefaultLeaseSeconds")]
    [InlineData("Workflow:Jobs:DefaultRetries")]
    [InlineData("Workflow:Jobs:DefaultTimeout")]
    [InlineData("Workflow:Distribution:PassSeconds")]
    [InlineData("Workflow:Definitions:CacheMinutes")]
    [InlineData("Workflow:Retention:HistoryDays")]
    [InlineData("Workflow:Retention:MessagingDays")]
    [InlineData("Workflow:Retention:IncidentDays")]
    [InlineData("Workflow:Messages:KeepFor")]
    public void A_wrong_value_is_reported_with_its_key(string key)
    {
        var options = new WorkflowOptions();
        SetWrongValue(options, key);

        var failure = Assert.Single(options.Validate());
        Assert.StartsWith(key + " ", failure, StringComparison.Ordinal);
    }

    [Fact]
    public void Every_wrong_value_is_reported_not_only_the_first()
    {
        var options = new WorkflowOptions();
        options.Workers.TimerBatch = 0;
        options.Retention.HistoryDays = -1;
        options.Messages.KeepFor = "a week";

        Assert.Equal(3, options.Validate().Count);
    }

    [Fact]
    public void Zero_retries_are_valid()
    {
        var options = new WorkflowOptions();
        options.Engine.CommandRetries = 0;
        options.Jobs.DefaultRetries = 0;

        Assert.Empty(options.Validate());
    }

    [Theory]
    [InlineData("")]
    [InlineData("30m")]
    [InlineData("00:30:00")]
    [InlineData("PT0S")]
    [InlineData("-PT5M")]
    public void A_duration_must_be_ISO_8601_and_positive(string value)
    {
        var options = new WorkflowOptions();
        options.Jobs.DefaultTimeout = value;

        var failure = Assert.Single(options.Validate());
        Assert.StartsWith("Workflow:Jobs:DefaultTimeout ", failure, StringComparison.Ordinal);
    }

    [Fact]
    public void Reading_a_duration_that_was_never_checked_says_which_key_is_wrong()
    {
        var options = new WorkflowOptions();
        options.Messages.KeepFor = "soon";

        var exception = Assert.Throws<FormatException>(() => options.Messages.GetKeepFor());
        Assert.Contains("Workflow:Messages:KeepFor", exception.Message, StringComparison.Ordinal);
    }

    private static void SetWrongValue(WorkflowOptions options, string key)
    {
        switch (key)
        {
            case "Workflow:Engine:MaxAutomaticSteps": options.Engine.MaxAutomaticSteps = 0; break;
            case "Workflow:Engine:CommandRetries": options.Engine.CommandRetries = -1; break;
            case "Workflow:Workers:TimerPollSeconds": options.Workers.TimerPollSeconds = 0; break;
            case "Workflow:Workers:TimerBatch": options.Workers.TimerBatch = 0; break;
            case "Workflow:Workers:LeaseSeconds": options.Workers.LeaseSeconds = 0; break;
            case "Workflow:Workers:MaxTimerAttempts": options.Workers.MaxTimerAttempts = 0; break;
            case "Workflow:Jobs:DefaultLeaseSeconds": options.Jobs.DefaultLeaseSeconds = 0; break;
            case "Workflow:Jobs:DefaultRetries": options.Jobs.DefaultRetries = -1; break;
            case "Workflow:Jobs:DefaultTimeout": options.Jobs.DefaultTimeout = "half an hour"; break;
            case "Workflow:Distribution:PassSeconds": options.Distribution.PassSeconds = 0; break;
            case "Workflow:Definitions:CacheMinutes": options.Definitions.CacheMinutes = 0; break;
            case "Workflow:Retention:HistoryDays": options.Retention.HistoryDays = 0; break;
            case "Workflow:Retention:MessagingDays": options.Retention.MessagingDays = 0; break;
            case "Workflow:Retention:IncidentDays": options.Retention.IncidentDays = 0; break;
            case "Workflow:Messages:KeepFor": options.Messages.KeepFor = "a week"; break;
            default: throw new ArgumentOutOfRangeException(nameof(key), key, "No wrong value is written for this key.");
        }
    }
}
