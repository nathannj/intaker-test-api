using TaskTrackingSystem.Domain.Entities;

namespace TaskTrackingSystem.Domain.ReadModels;

/// <summary>
/// A sprint (without its tasks) plus story point totals over its tasks, computed by the database so that
/// reporting never has to load every task. Points of unestimated tasks count as 0.
/// </summary>
/// <param name="DonePoints">Points of every task currently in Done.</param>
/// <param name="DoneByEndPoints">
/// Points of Done tasks completed before the end of the sprint's last day (<see cref="Sprint.GetEndExclusiveUtc"/>).
/// Done tasks with no completion time (completed before it was tracked) count as on time.
/// </param>
/// <param name="ScopeAddedPoints">Points of tasks created after the planning grace period from the sprint's first day.</param>
public record SprintTaskTotals(
    Sprint Sprint,
    int TaskCount,
    int UnestimatedTaskCount,
    int PlannedPoints,
    int DonePoints,
    int DoneByEndPoints,
    int ScopeAddedPoints);
