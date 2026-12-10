using TaskTrackingSystem.Domain.Entities;
using TaskTrackingSystem.Domain.ReadModels;

namespace TaskTrackingSystem.Domain.Repositories;

public interface ISprintRepository : IRepository<Sprint>
{
    Task<IReadOnlyList<Sprint>> GetByTeamIdAsync(Guid teamId, CancellationToken cancellationToken = default);
    Task<Sprint?> GetWithTasksAsync(Guid sprintId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Every sprint of a team with its task totals, oldest first. One row per sprint, aggregated in the database.
    /// </summary>
    /// <param name="planningGraceDays">Tasks created this many days or more after a sprint's first day count as scope added.</param>
    Task<IReadOnlyList<SprintTaskTotals>> GetTaskTotalsByTeamIdAsync(
        Guid teamId, int planningGraceDays, CancellationToken cancellationToken = default);
}
