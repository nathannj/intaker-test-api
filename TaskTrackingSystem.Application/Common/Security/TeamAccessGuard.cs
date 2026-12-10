using FluentValidation.Results;
using TaskTrackingSystem.Application.Common.Exceptions;
using TaskTrackingSystem.Application.Common.Interfaces;
using TaskTrackingSystem.Domain.Entities;
using TaskTrackingSystem.Domain.Repositories;

namespace TaskTrackingSystem.Application.Common.Security;

public class TeamAccessGuard : ITeamAccessGuard
{
    private readonly ICurrentUserService _currentUserService;
    private readonly IUserRepository _userRepository;
    private readonly ISprintRepository _sprintRepository;

    public TeamAccessGuard(
        ICurrentUserService currentUserService,
        IUserRepository userRepository,
        ISprintRepository sprintRepository)
    {
        _currentUserService = currentUserService;
        _userRepository = userRepository;
        _sprintRepository = sprintRepository;
    }

    public async Task<bool> CanAccessTeamAsync(Guid teamId, CancellationToken cancellationToken = default)
    {
        if (_currentUserService.IsAdmin)
            return true;

        // Read from the database rather than the token, so moving a user to another team takes effect immediately.
        var ownTeamId = await _currentUserService.GetTeamIdAsync(cancellationToken);
        return ownTeamId.HasValue && ownTeamId.Value == teamId;
    }

    public async Task EnsureCanAccessTeamAsync(Guid teamId, string resourceName, object resourceKey, CancellationToken cancellationToken = default)
    {
        if (!await CanAccessTeamAsync(teamId, cancellationToken))
            throw new NotFoundException(resourceName, resourceKey);
    }

    public async Task<Guid> EnsureCanAccessTaskAsync(SprintTask task, CancellationToken cancellationToken = default)
    {
        // SprintId is a required FK, so the sprint exists; treat a missing one as not found all the same.
        var sprint = await _sprintRepository.GetByIdAsync(task.SprintId, cancellationToken)
            ?? throw new NotFoundException(nameof(SprintTask), task.Id);

        await EnsureCanAccessTeamAsync(sprint.TeamId, nameof(SprintTask), task.Id, cancellationToken);
        return sprint.TeamId;
    }

    public async Task EnsureAssigneeIsTeamMemberAsync(Guid? assigneeId, Guid teamId, CancellationToken cancellationToken = default)
    {
        if (assigneeId is null)
            return;

        var assignee = await _userRepository.GetByIdAsync(assigneeId.Value, cancellationToken);
        if (assignee?.TeamId != teamId)
        {
            throw new ValidationException(new[]
            {
                new ValidationFailure("AssigneeId", "Assignee must be a member of the sprint's team.")
            });
        }
    }
}
