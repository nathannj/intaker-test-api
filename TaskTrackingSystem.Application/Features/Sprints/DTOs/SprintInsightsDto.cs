namespace TaskTrackingSystem.Application.Features.Sprints.DTOs;

public record SprintInsightsDto(
    Guid TeamId,
    string TeamName,
    CapacityBaselineDto? Baseline,
    SprintTrendDto Trend,
    IReadOnlyList<SprintInsightDto> Sprints,
    DateTime GeneratedAtUtc);

public record CapacityBaselineDto(
    double MedianPointsPerDay,
    double MinPointsPerDay,
    double MaxPointsPerDay,
    int SprintsConsidered);

public record SprintTrendDto(
    string Direction,
    double? RecentCompletionRate,
    double? PreviousCompletionRate,
    double? VelocityChange,
    int SprintsPerWindow);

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
