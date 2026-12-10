using TaskTrackingSystem.Domain.Entities;
using TaskTrackingSystem.Domain.ReadModels;

namespace TaskTrackingSystem.Domain.Repositories;

public interface ISprintRepository : IRepository<Sprint>
{
    Task<IReadOnlyList<Sprint>> GetByTeamIdAsync(Guid teamId, CancellationToken cancellationToken = default);
    Task<Sprint?> GetWithTasksAsync(Guid sprintId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<SprintTaskTotals>> GetTaskTotalsByTeamIdAsync(
        Guid teamId, int planningGraceDays, CancellationToken cancellationToken = default);
}
