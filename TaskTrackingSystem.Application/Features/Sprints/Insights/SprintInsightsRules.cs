namespace TaskTrackingSystem.Application.Features.Sprints.Insights;

/// <summary>
/// Thresholds behind sprint health and capacity. Kept in one place so they are easy to find, explain and tune;
/// making them configurable per team is deliberately out of scope for now.
/// </summary>
public static class SprintInsightsRules
{
    /// <summary>How many of the most recent finished sprints the capacity baseline looks at.</summary>
    public const int BaselineWindow = 5;

    /// <summary>Fewer finished sprints than this and we say "not enough history" rather than guess.</summary>
    public const int MinSprintsForBaseline = 2;

    /// <summary>Planned more than this multiple of the typical capacity counts as overcommitted.</summary>
    public const double OvercommitRatio = 1.2;

    /// <summary>
    /// An active sprint is at risk when the share of time used is ahead of the share of points done by more than this.
    /// Generous on purpose: work in progress means "done" always lags time a little.
    /// </summary>
    public const double AtRiskLag = 0.25;

    /// <summary>A finished sprint that delivered less than this share of its planned points under-delivered.</summary>
    public const double MinHealthyCompletionRate = 0.7;

    /// <summary>Tasks created within this long of the sprint start count as planned, not as scope added mid-sprint.</summary>
    public static readonly TimeSpan PlanningGrace = TimeSpan.FromDays(1);

    /// <summary>The trend compares the average of the last N finished sprints with the N before them.</summary>
    public const int TrendWindow = 3;

    /// <summary>Change in completion rate (in absolute terms, 0.1 = 10 percentage points) needed to call a trend.</summary>
    public const double TrendThreshold = 0.1;
}

public enum SprintPhase { Upcoming, Active, Closed }

public enum SprintHealth { Healthy, AtRisk, Overcommitted, UnderDelivered, NotEnoughData }

public enum TrendDirection { Improving, Declining, Stable, NotEnoughData }
