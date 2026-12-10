using MediatR;
using TaskTrackingSystem.Application.Common;
using TaskTrackingSystem.Application.Common.Exceptions;
using TaskTrackingSystem.Application.Common.Interfaces;
using TaskTrackingSystem.Domain.Repositories;

namespace TaskTrackingSystem.Application.Features.Tasks.Commands.DeleteTask;

public class DeleteTaskCommandHandler : IRequestHandler<DeleteTaskCommand, Unit>
{
    private readonly ISprintTaskRepository _taskRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICacheService _cacheService;
    private readonly ITeamAccessGuard _teamAccess;

    public DeleteTaskCommandHandler(
        ISprintTaskRepository taskRepository,
        IUnitOfWork unitOfWork,
        ICacheService cacheService,
        ITeamAccessGuard teamAccess)
    {
        _taskRepository = taskRepository;
        _unitOfWork = unitOfWork;
        _cacheService = cacheService;
        _teamAccess = teamAccess;
    }

    public async Task<Unit> Handle(DeleteTaskCommand request, CancellationToken cancellationToken)
    {
        var task = await _taskRepository.GetByIdAsync(request.Id, cancellationToken)
            ?? throw new NotFoundException(nameof(Domain.Entities.SprintTask), request.Id);

        var teamId = await _teamAccess.EnsureCanAccessTaskAsync(task, cancellationToken);

        _taskRepository.Remove(task);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        await _cacheService.RemoveAsync(CacheKeys.SprintsByTeam(teamId), cancellationToken);

        return Unit.Value;
    }
}
