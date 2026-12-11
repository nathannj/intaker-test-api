namespace TaskTrackingSystem.Application.Features.Tasks.DTOs;

public record TaskDto(
    Guid Id,
    string Title,
    string? Description,
    string Status,
    int? StoryPoints,
    Guid? AssigneeId,
    string? AssigneeName,
    Guid SprintId,
    Guid CreatedByUserId,
    DateTime CreatedAtUtc,
    DateTime? UpdatedAtUtc);
