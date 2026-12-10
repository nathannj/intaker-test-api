using Microsoft.EntityFrameworkCore;
using TaskTrackingSystem.Domain.Entities;
using TaskTrackingSystem.Domain.Enums;
using TaskTrackingSystem.Domain.ReadModels;
using TaskTrackingSystem.Domain.Repositories;

namespace TaskTrackingSystem.Infrastructure.Persistence.Repositories;

public class SprintRepository : Repository<Sprint>, ISprintRepository
{
    public SprintRepository(ApplicationDbContext context) : base(context) { }

    public override async Task<IReadOnlyList<Sprint>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        return await DbSet
            .Include(s => s.Tasks)
            .Include(s => s.Team)
            .OrderBy(s => s.StartDate)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Sprint>> GetByTeamIdAsync(Guid teamId, CancellationToken cancellationToken = default)
    {
        return await DbSet
            .Include(s => s.Tasks)
            .Include(s => s.Team)
            .Where(s => s.TeamId == teamId)
            .OrderBy(s => s.StartDate)
            .ToListAsync(cancellationToken);
    }

    public async Task<Sprint?> GetWithTasksAsync(Guid sprintId, CancellationToken cancellationToken = default)
    {
        return await DbSet
            .Include(s => s.Tasks)
                .ThenInclude(t => t.Assignee)
            .FirstOrDefaultAsync(s => s.Id == sprintId, cancellationToken);
    }

    public async Task<IReadOnlyList<SprintTaskTotals>> GetTaskTotalsByTeamIdAsync(
        Guid teamId, int planningGraceDays, CancellationToken cancellationToken = default)
    {
        var sprints = await DbSet
            .AsNoTracking()
            .Where(s => s.TeamId == teamId)
            .OrderBy(s => s.StartDate)
            .ThenBy(s => s.EndDate)
            .ToListAsync(cancellationToken);

        // One GROUP BY over the team's tasks: the database returns a row of sums per sprint instead of every task.
        // The date rules mirror Sprint.GetEndExclusiveUtc (end date inclusive) and the planning grace period.
        // The explicit join (rather than t.Sprint) keeps it a single GROUP BY; navigations here make EF emit a
        // correlated subquery per sprint.
        var totals = await (
                from t in Context.SprintTasks.AsNoTracking()
                join s in Context.Sprints.AsNoTracking() on t.SprintId equals s.Id
                where s.TeamId == teamId
                select new
                {
                    t.SprintId,
                    Points = t.StoryPoints ?? 0,
                    Unestimated = t.StoryPoints == null ? 1 : 0,
                    Done = t.Status == SprintTaskStatus.Done ? 1 : 0,
                    DoneByEnd = t.Status == SprintTaskStatus.Done
                                && (t.CompletedAtUtc == null || t.CompletedAtUtc < s.EndDate.Date.AddDays(1)) ? 1 : 0,
                    Added = t.CreatedAtUtc >= s.StartDate.Date.AddDays(planningGraceDays) ? 1 : 0,
                })
            .GroupBy(x => x.SprintId)
            .Select(g => new
            {
                SprintId = g.Key,
                TaskCount = g.Count(),
                Unestimated = g.Sum(x => x.Unestimated),
                Planned = g.Sum(x => x.Points),
                Done = g.Sum(x => x.Done * x.Points),
                DoneByEnd = g.Sum(x => x.DoneByEnd * x.Points),
                Added = g.Sum(x => x.Added * x.Points),
            })
            .ToDictionaryAsync(x => x.SprintId, cancellationToken);

        return sprints
            .Select(s => totals.TryGetValue(s.Id, out var t)
                ? new SprintTaskTotals(s, t.TaskCount, t.Unestimated, t.Planned, t.Done, t.DoneByEnd, t.Added)
                : new SprintTaskTotals(s, 0, 0, 0, 0, 0, 0))
            .ToList();
    }
}
