namespace TaskTrackingSystem.Application.Features.Sprints.DTOs;

/// <summary>Sprint planning insights for one team: a capacity baseline, a trend, and per-sprint health.</summary>
/// <param name="Baseline">What the team typically completes per day; null until enough sprints have finished.</param>
/// <param name="Sprints">Every sprint of the team, oldest first.</param>
/// <param name="GeneratedAtUtc">The "now" the phases and health were evaluated against.</param>
public record SprintInsightsDto(
    Guid TeamId,
    string TeamName,
    CapacityBaselineDto? Baseline,
    SprintTrendDto Trend,
    IReadOnlyList<SprintInsightDto> Sprints,
    DateTime GeneratedAtUtc);

/// <summary>
/// Story points the team completed per sprint day, over its most recent finished sprints.
/// Per day rather than per sprint so sprints of different lengths are comparable;
/// multiply by a sprint's length in days to get a suggested capacity.
/// </summary>
public record CapacityBaselineDto(
    double MedianPointsPerDay,
    double MinPointsPerDay,
    double MaxPointsPerDay,
    int SprintsConsidered);

/// <param name="Direction">Improving, Declining, Stable or NotEnoughData, based on the share of planned points delivered.</param>
/// <param name="RecentCompletionRate">Average share of planned points delivered over the most recent sprints (0-1).</param>
/// <param name="PreviousCompletionRate">The same, for the sprints before those.</param>
/// <param name="VelocityChange">Relative change in median points per day, recent vs previous (0.1 = +10%).</param>
/// <param name="SprintsPerWindow">How many sprints are in each of the two windows compared.</param>
public record SprintTrendDto(
    string Direction,
    double? RecentCompletionRate,
    double? PreviousCompletionRate,
    double? VelocityChange,
    int SprintsPerWindow);

/// <param name="Phase">Upcoming, Active or Closed.</param>
/// <param name="DurationDays">Calendar days, counting both the start and end date.</param>
/// <param name="PlannedPoints">Points of every task in the sprint (unestimated tasks count as 0).</param>
/// <param name="CompletedPoints">Points of Done tasks; for a closed sprint only those finished by its end date.</param>
/// <param name="CompletedLatePoints">Points of tasks in a closed sprint that were marked Done after it ended.</param>
/// <param name="ScopeAddedPoints">Points of tasks created after the sprint's first day.</param>
/// <param name="CompletionRate">CompletedPoints / PlannedPoints (0-1); null when nothing is estimated.</param>
/// <param name="ElapsedRatio">Share of the sprint's time that has passed (0-1); null unless the sprint is active.</param>
/// <param name="SuggestedPoints">Typical capacity for a sprint of this length, from sprints that finished before it started.</param>
/// <param name="Health">Healthy, AtRisk, Overcommitted, UnderDelivered or NotEnoughData.</param>
/// <param name="HealthReason">One sentence explaining <paramref name="Health"/>, for display.</param>
public record SprintInsightDto(
    Guid SprintId,
    string Name,
    DateTime StartDate,
    DateTime EndDate,
    string Phase,
    int DurationDays,
    int TaskCount,
    int UnestimatedTaskCount,
    int PlannedPoints,
    int CompletedPoints,
    int CompletedLatePoints,
    int ScopeAddedPoints,
    double? CompletionRate,
    double? ElapsedRatio,
    int? SuggestedPoints,
    int? SuggestedMinPoints,
    int? SuggestedMaxPoints,
    string Health,
    string HealthReason);
