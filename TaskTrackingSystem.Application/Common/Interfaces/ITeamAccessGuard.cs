using TaskTrackingSystem.Domain.Entities;

namespace TaskTrackingSystem.Application.Common.Interfaces;

/// <summary>
/// Enforces the role rules from the API docs: Admins can access every team's resources,
/// Members only their own team's sprints, tasks and member list.
/// </summary>
public interface ITeamAccessGuard
{
    /// <summary>True when the current user may read or change resources owned by <paramref name="teamId"/>.</summary>
    Task<bool> CanAccessTeamAsync(Guid teamId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Throws <see cref="Exceptions.NotFoundException"/> for the given resource when the current user may not access
    /// <paramref name="teamId"/>. Not found (404) rather than forbidden (403) so IDs from other teams are not confirmed to exist.
    /// </summary>
    Task EnsureCanAccessTeamAsync(Guid teamId, string resourceName, object resourceKey, CancellationToken cancellationToken = default);

    /// <summary>
    /// Resolves the team that owns <paramref name="task"/> (through its sprint), checks the current user may access it,
    /// and returns that team's id. Throws <see cref="Exceptions.NotFoundException"/> for the task otherwise.
    /// </summary>
    Task<Guid> EnsureCanAccessTaskAsync(SprintTask task, CancellationToken cancellationToken = default);

    /// <summary>
    /// Throws a validation error when <paramref name="assigneeId"/> is set and is not a member of <paramref name="teamId"/>.
    /// Applies to Admins too: it is a data rule (tasks are assigned within the sprint's team), not an access rule.
    /// </summary>
    Task EnsureAssigneeIsTeamMemberAsync(Guid? assigneeId, Guid teamId, CancellationToken cancellationToken = default);
}
