using TaskTrackingSystem.Domain.Common;

namespace TaskTrackingSystem.Domain.Entities;

public class Sprint : BaseEntity
{
    public string Name { get; set; } = string.Empty;
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }

    public Guid TeamId { get; set; }
    public Team Team { get; set; } = null!;

    public ICollection<SprintTask> Tasks { get; set; } = new List<SprintTask>();

    // Dates are picked as whole days and the end date is inclusive: a sprint ending on the 14th
    // runs until the end of the 14th (UTC). Methods rather than properties so EF does not map them.

    /// <summary>The first instant after the sprint (start of the day after <see cref="EndDate"/>).</summary>
    public DateTime GetEndExclusiveUtc() => EndDate.Date.AddDays(1);

    /// <summary>Sprint length in whole calendar days, counting both the start and end day.</summary>
    public int GetDurationDays() => Math.Max(1, (GetEndExclusiveUtc() - StartDate.Date).Days);

    public bool IsActiveAt(DateTime utcNow) => StartDate.Date <= utcNow && utcNow < GetEndExclusiveUtc();

    public bool HasEndedAt(DateTime utcNow) => utcNow >= GetEndExclusiveUtc();
}
