using MediatR;

namespace TaskTrackingSystem.Application.Features.Tasks.Commands.UpdateTaskStoryPoints;

public record UpdateTaskStoryPointsCommand(Guid Id, int? StoryPoints) : IRequest<Unit>;
