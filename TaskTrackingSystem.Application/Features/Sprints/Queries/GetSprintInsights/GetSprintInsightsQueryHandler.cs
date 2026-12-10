using MediatR;
using TaskTrackingSystem.Application.Common.Exceptions;
using TaskTrackingSystem.Application.Common.Interfaces;
using TaskTrackingSystem.Application.Features.Sprints.DTOs;
using TaskTrackingSystem.Application.Features.Sprints.Insights;
using TaskTrackingSystem.Domain.Entities;
using TaskTrackingSystem.Domain.Repositories;

namespace TaskTrackingSystem.Application.Features.Sprints.Queries.GetSprintInsights;

/// <summary>
/// Loads a team's sprints with their tasks and hands them to <see cref="SprintInsightsCalculator"/>.
/// Not cached: it depends on the current time and on every task move, and is cheap at one team's scale.
/// </summary>
public class GetSprintInsightsQueryHandler : IRequestHandler<GetSprintInsightsQuery, SprintInsightsDto>
{
    private readonly ISprintRepository _sprintRepository;
    private readonly ITeamRepository _teamRepository;
    private readonly ICurrentUserService _currentUserService;
    private readonly TimeProvider _timeProvider;

    public GetSprintInsightsQueryHandler(
        ISprintRepository sprintRepository,
        ITeamRepository teamRepository,
        ICurrentUserService currentUserService,
        TimeProvider timeProvider)
    {
        _sprintRepository = sprintRepository;
        _teamRepository = teamRepository;
        _currentUserService = currentUserService;
        _timeProvider = timeProvider;
    }

    public async Task<SprintInsightsDto> Handle(GetSprintInsightsQuery request, CancellationToken cancellationToken)
    {
        var teamId = await ResolveTeamIdAsync(request.TeamId, cancellationToken);

        var team = await _teamRepository.GetByIdAsync(teamId, cancellationToken)
            ?? throw new NotFoundException(nameof(Team), teamId);

        var sprints = await _sprintRepository.GetByTeamIdAsync(teamId, cancellationToken);

        return SprintInsightsCalculator.Calculate(team.Id, team.Name, sprints, _timeProvider.GetUtcNow().UtcDateTime);
    }

    private async Task<Guid> ResolveTeamIdAsync(Guid? requestedTeamId, CancellationToken cancellationToken)
    {
        if (_currentUserService.IsAdmin)
        {
            return requestedTeamId
                ?? throw new InvalidOperationException("Admin users must specify a TeamId to view sprint insights.");
        }

        var ownTeamId = await _currentUserService.GetTeamIdAsync(cancellationToken)
            ?? throw new InvalidOperationException("User does not belong to a team.");

        if (requestedTeamId.HasValue && requestedTeamId.Value != ownTeamId)
            throw new UnauthorizedAccessException("You can only view insights for your own team.");

        return ownTeamId;
    }
}
