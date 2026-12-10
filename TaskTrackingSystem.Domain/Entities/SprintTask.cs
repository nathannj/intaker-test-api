using TaskTrackingSystem.Domain.Common;
using TaskTrackingSystem.Domain.Enums;

namespace TaskTrackingSystem.Domain.Entities;

public class SprintTask : BaseEntity
{
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public SprintTaskStatus Status { get; set; } = SprintTaskStatus.ToDo;

    /// <summary>Story point estimate (1-100). Null means not yet estimated.</summary>
    public int? StoryPoints { get; set; }

    /// <summary>
    /// When the task last moved into Done (UTC). Null while the task is not Done.
    /// Used by sprint insights to tell work finished inside the sprint from work finished late.
    /// </summary>
    public DateTime? CompletedAtUtc { get; set; }

    public Guid? AssigneeId { get; set; }
    public User? Assignee { get; set; }

    public Guid SprintId { get; set; }
    public Sprint Sprint { get; set; } = null!;

    public Guid CreatedByUserId { get; set; }
    public User CreatedByUser { get; set; } = null!;

    /// <summary>
    /// Moves the task to a board column, keeping <see cref="CompletedAtUtc"/> consistent:
    /// it is stamped on entering Done and cleared when the task is reopened.
    /// </summary>
    public void ChangeStatus(SprintTaskStatus status, DateTime utcNow)
    {
        if (Status == status)
            return;

        Status = status;
        CompletedAtUtc = status == SprintTaskStatus.Done ? utcNow : null;
    }
}
