using FluentValidation;

namespace TaskTrackingSystem.Application.Features.Tasks.Commands.UpdateTask;

public class UpdateTaskCommandValidator : AbstractValidator<UpdateTaskCommand>
{
    public UpdateTaskCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();

        RuleFor(x => x.Title)
            .NotEmpty()
            .MaximumLength(200);

        RuleFor(x => x.Description)
            .MaximumLength(2000);

        RuleFor(x => x.StoryPoints)
            .InclusiveBetween(1, 100)
            .When(x => x.StoryPoints.HasValue)
            .WithMessage("Story points must be a whole number between 1 and 100.");
    }
}
