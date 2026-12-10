namespace TaskTrackingSystem.Application.Features.Sprints.Insights;

public static class SprintInsightsRules
{
    // Capacity: median points per day over the last N finished sprints; needs at least MinSprintsForBaseline.
    public const int BaselineWindow = 5;
    public const int MinSprintsForBaseline = 2;

    // Planned above this multiple of typical capacity = overcommitted.
    public const double OvercommitRatio = 1.2;

    // Active sprint is at risk when time used is this far ahead of points done (0.25 = 25 points of percentage).
    public const double AtRiskLag = 0.25;

    // Finished sprint delivering less than this share of its plan = under-delivered.
    public const double MinHealthyCompletionRate = 0.7;

    // Tasks created this many days after the sprint starts count as scope added mid-sprint.
    public const int PlanningGraceDays = 1;

    // Trend: last N finished sprints vs the N before; smaller changes in completion rate are "stable".
    public const int TrendWindow = 3;
    public const double TrendThreshold = 0.1;
}

public enum SprintPhase { Upcoming, Active, Closed }

public enum SprintHealth { Healthy, AtRisk, Overcommitted, UnderDelivered, NotEnoughData }

public enum TrendDirection { Improving, Declining, Stable, NotEnoughData }
