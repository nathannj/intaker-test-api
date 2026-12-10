using MediatR;
using TaskTrackingSystem.Application.Features.Sprints.DTOs;

namespace TaskTrackingSystem.Application.Features.Sprints.Queries.GetSprintInsights;

/// <param name="TeamId">Required for Admins. Members always get their own team; another team's id is forbidden.</param>
public record GetSprintInsightsQuery(Guid? TeamId) : IRequest<SprintInsightsDto>;
