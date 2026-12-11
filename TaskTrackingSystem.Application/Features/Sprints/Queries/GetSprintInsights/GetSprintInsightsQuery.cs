using MediatR;
using TaskTrackingSystem.Application.Features.Sprints.DTOs;

namespace TaskTrackingSystem.Application.Features.Sprints.Queries.GetSprintInsights;

public record GetSprintInsightsQuery(Guid? TeamId) : IRequest<SprintInsightsDto>;
