using TaskTrackingSystem.Domain.Entities;

namespace TaskTrackingSystem.Domain.ReadModels;

public record SprintTaskTotals(
    Sprint Sprint,
    int TaskCount,
    int UnestimatedTaskCount,
    int PlannedPoints,
    int DonePoints,
    int DoneByEndPoints,
    int ScopeAddedPoints);
