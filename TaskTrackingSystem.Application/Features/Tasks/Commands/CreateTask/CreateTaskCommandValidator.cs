using FluentValidation;

namespace TaskTrackingSystem.Application.Features.Tasks.Commands.CreateTask;

public class CreateTaskCommandValidator : AbstractValidator<CreateTaskCommand>
{
    public CreateTaskCommandValidator()
    {
        RuleFor(x => x.Title)
            .NotEmpty()
            .MaximumLength(200);

        RuleFor(x => x.Description)
            .MaximumLength(2000);

        RuleFor(x => x.StoryPoints)
            .InclusiveBetween(1, 100)
            .When(x => x.StoryPoints.HasValue)
            .WithMessage("Story points must be a whole number between 1 and 100.");

        RuleFor(x => x.SprintId)
            .NotEmpty();
    }
}
