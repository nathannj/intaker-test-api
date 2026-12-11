using FluentValidation;

namespace TaskTrackingSystem.Application.Features.Sprints.Queries.GetSprintInsights;

public class GetSprintInsightsQueryValidator : AbstractValidator<GetSprintInsightsQuery>
{
    public GetSprintInsightsQueryValidator()
    {
        RuleFor(x => x.TeamId)
            .NotEqual(Guid.Empty)
            .When(x => x.TeamId.HasValue)
            .WithMessage("TeamId must be a valid team id.");
    }
}
