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

    // Sprint dates are whole days and the end date is included (UTC).

    public DateTime GetEndExclusiveUtc() => EndDate.Date.AddDays(1);

    public int GetDurationDays() => Math.Max(1, (GetEndExclusiveUtc() - StartDate.Date).Days);

    public bool IsActiveAt(DateTime utcNow) => StartDate.Date <= utcNow && utcNow < GetEndExclusiveUtc();

    public bool HasEndedAt(DateTime utcNow) => utcNow >= GetEndExclusiveUtc();
}
