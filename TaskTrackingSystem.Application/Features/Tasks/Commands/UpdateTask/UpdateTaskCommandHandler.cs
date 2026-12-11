using MediatR;
using TaskTrackingSystem.Application.Common.Exceptions;
using TaskTrackingSystem.Application.Common.Interfaces;
using TaskTrackingSystem.Application.Features.Tasks.DTOs;
using TaskTrackingSystem.Domain.Repositories;

namespace TaskTrackingSystem.Application.Features.Tasks.Commands.UpdateTask;

public class UpdateTaskCommandHandler : IRequestHandler<UpdateTaskCommand, TaskDto>
{
    private readonly ISprintTaskRepository _taskRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ITeamAccessGuard _teamAccess;

    public UpdateTaskCommandHandler(ISprintTaskRepository taskRepository, IUnitOfWork unitOfWork, ITeamAccessGuard teamAccess)
    {
        _taskRepository = taskRepository;
        _unitOfWork = unitOfWork;
        _teamAccess = teamAccess;
    }

    public async Task<TaskDto> Handle(UpdateTaskCommand request, CancellationToken cancellationToken)
    {
        var task = await _taskRepository.GetByIdAsync(request.Id, cancellationToken)
            ?? throw new NotFoundException(nameof(Domain.Entities.SprintTask), request.Id);

        var teamId = await _teamAccess.EnsureCanAccessTaskAsync(task, cancellationToken);

        // Only check a new assignee: existing data has tasks assigned outside the team, and the client sends the
        // assignee back on every edit, so checking an unchanged one would block unrelated edits such as a title fix.
        if (request.AssigneeId != task.AssigneeId)
            await _teamAccess.EnsureAssigneeIsTeamMemberAsync(request.AssigneeId, teamId, cancellationToken);

        task.Title = request.Title;
        task.Description = request.Description;
        task.AssigneeId = request.AssigneeId;

        _taskRepository.Update(task);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return new TaskDto(
            task.Id, task.Title, task.Description, task.Status.ToString(),
            task.AssigneeId, null, task.SprintId, task.CreatedByUserId,
            task.CreatedAtUtc, task.UpdatedAtUtc);
    }
}
