using FluentValidation;

namespace TaskTrackingSystem.Application.Features.Tasks.Commands.UpdateTaskStoryPoints;

public class UpdateTaskStoryPointsCommandValidator : AbstractValidator<UpdateTaskStoryPointsCommand>
{
    public UpdateTaskStoryPointsCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();

        RuleFor(x => x.StoryPoints)
            .InclusiveBetween(1, 100)
            .When(x => x.StoryPoints.HasValue)
            .WithMessage("Story points must be a whole number between 1 and 100.");
    }
}
