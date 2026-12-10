using TaskTrackingSystem.Application.Features.Sprints.DTOs;
using TaskTrackingSystem.Domain.Entities;
using TaskTrackingSystem.Domain.Enums;
using static TaskTrackingSystem.Application.Features.Sprints.Insights.SprintInsightsRules;

namespace TaskTrackingSystem.Application.Features.Sprints.Insights;

/// <summary>
/// Turns a team's sprints (with their tasks) into planning insights. Pure: no I/O and the clock is passed in,
/// so every rule can be unit tested with fixed dates.
/// </summary>
public static class SprintInsightsCalculator
{
    public static SprintInsightsDto Calculate(Guid teamId, string teamName, IEnumerable<Sprint> sprints, DateTime utcNow)
    {
        var facts = sprints
            .OrderBy(s => s.StartDate)
            .ThenBy(s => s.EndDate)
            .Select(s => SprintFacts.From(s, utcNow))
            .ToList();

        // Sprints that can teach us something about capacity: finished, and with at least some estimates.
        var history = facts
            .Where(f => f.Phase == SprintPhase.Closed && f.PlannedPoints > 0)
            .OrderBy(f => f.Sprint.EndDate)
            .ToList();

        var rows = facts
            .Select(f => ToDto(f, BaselineBefore(history, f.Sprint), utcNow))
            .ToList();

        return new SprintInsightsDto(teamId, teamName, Baseline(history), Trend(history), rows, utcNow);
    }

    /// <summary>
    /// The baseline as it was when <paramref name="sprint"/> started: only sprints that had already ended count,
    /// so a past sprint is judged by what the team knew at the time, not with hindsight.
    /// </summary>
    private static CapacityBaselineDto? BaselineBefore(IReadOnlyList<SprintFacts> history, Sprint sprint) =>
        Baseline(history.Where(h => h.Sprint.Id != sprint.Id && h.Sprint.EndDate.Date <= sprint.StartDate.Date));

    private static CapacityBaselineDto? Baseline(IEnumerable<SprintFacts> closedHistory)
    {
        var recent = closedHistory.TakeLast(BaselineWindow).ToList();
        if (recent.Count < MinSprintsForBaseline)
            return null;

        var perDay = recent.Select(f => f.PointsPerDay).ToList();
        return new CapacityBaselineDto(
            Round(Median(perDay), 2),
            Round(perDay.Min(), 2),
            Round(perDay.Max(), 2),
            recent.Count);
    }

    private static SprintTrendDto Trend(IReadOnlyList<SprintFacts> history)
    {
        var window = Math.Min(TrendWindow, history.Count / 2);
        if (window < 2)
            return new SprintTrendDto(nameof(TrendDirection.NotEnoughData), null, null, null, 0);

        var recent = history.TakeLast(window).ToList();
        var previous = history.SkipLast(window).TakeLast(window).ToList();

        var recentRate = recent.Average(f => f.CompletionRate!.Value);
        var previousRate = previous.Average(f => f.CompletionRate!.Value);
        var change = recentRate - previousRate;

        var direction = change >= TrendThreshold ? TrendDirection.Improving
            : change <= -TrendThreshold ? TrendDirection.Declining
            : TrendDirection.Stable;

        var previousVelocity = Median(previous.Select(f => f.PointsPerDay).ToList());
        double? velocityChange = previousVelocity > 0
            ? Round(Median(recent.Select(f => f.PointsPerDay).ToList()) / previousVelocity - 1, 3)
            : null;

        return new SprintTrendDto(direction.ToString(), Round(recentRate, 3), Round(previousRate, 3), velocityChange, window);
    }

    private static SprintInsightDto ToDto(SprintFacts f, CapacityBaselineDto? baseline, DateTime utcNow)
    {
        int? suggested = baseline is null ? null : (int)Round(baseline.MedianPointsPerDay * f.DurationDays);
        int? suggestedMin = baseline is null ? null : (int)Round(baseline.MinPointsPerDay * f.DurationDays);
        int? suggestedMax = baseline is null ? null : (int)Round(baseline.MaxPointsPerDay * f.DurationDays);

        var (health, reason) = Assess(f, suggested);

        return new SprintInsightDto(
            f.Sprint.Id,
            f.Sprint.Name,
            f.Sprint.StartDate,
            f.Sprint.EndDate,
            f.Phase.ToString(),
            f.DurationDays,
            f.TaskCount,
            f.UnestimatedTaskCount,
            f.PlannedPoints,
            f.CompletedPoints,
            f.CompletedLatePoints,
            f.ScopeAddedPoints,
            f.CompletionRate is { } rate ? Round(rate, 3) : null,
            f.ElapsedRatio is { } elapsed ? Round(elapsed, 3) : null,
            suggested,
            suggestedMin,
            suggestedMax,
            health.ToString(),
            reason);
    }

    private static (SprintHealth Health, string Reason) Assess(SprintFacts f, int? suggested)
    {
        if (f.PlannedPoints == 0)
            return (SprintHealth.NotEnoughData, "No estimated tasks yet, so there is nothing to measure.");

        var overcommitted = suggested is > 0 && f.PlannedPoints > suggested.Value * OvercommitRatio;
        var overBy = suggested is > 0 ? DescribeExcess((double)f.PlannedPoints / suggested.Value) : "";
        var completion = f.CompletionRate!.Value;

        switch (f.Phase)
        {
            case SprintPhase.Closed when completion >= MinHealthyCompletionRate:
                return (SprintHealth.Healthy, $"Delivered {Percent(completion)}% of the {f.PlannedPoints} points planned.");

            case SprintPhase.Closed when overcommitted:
                return (SprintHealth.Overcommitted,
                    $"Planned {f.PlannedPoints} points, {overBy} the typical ~{suggested}, and delivered {Percent(completion)}%.");

            case SprintPhase.Closed:
                return (SprintHealth.UnderDelivered, $"Delivered only {Percent(completion)}% of the {f.PlannedPoints} points planned.");

            case SprintPhase.Active or SprintPhase.Upcoming when overcommitted:
                return (SprintHealth.Overcommitted,
                    $"{f.PlannedPoints} points planned, {overBy} the team's typical ~{suggested} for a sprint this long.");

            case SprintPhase.Active when f.ElapsedRatio!.Value - completion > AtRiskLag:
                return (SprintHealth.AtRisk,
                    $"{Percent(f.ElapsedRatio.Value)}% of the time has passed but only {Percent(completion)}% of points are done.");

            case SprintPhase.Active:
                return (SprintHealth.Healthy,
                    $"On pace: {Percent(f.ElapsedRatio!.Value)}% of the time has passed and {Percent(completion)}% of points are done.");

            default: // Upcoming
                return suggested is null
                    ? (SprintHealth.NotEnoughData, "Not enough finished sprints yet to suggest a capacity.")
                    : (SprintHealth.Healthy, $"{f.PlannedPoints} points planned, within the team's typical ~{suggested}.");
        }
    }

    /// <summary>"50% above" reads well; "1000% above" does not, so large overruns become "11x".</summary>
    private static string DescribeExcess(double ratio) =>
        ratio >= 2 ? $"{Round(ratio, 1)}x" : $"{Percent(ratio - 1)}% above";

    private static int Percent(double ratio) => (int)Round(ratio * 100);

    /// <summary>Rounds halves away from zero (0.3125 -> 0.313), which is what people expect when reading percentages.</summary>
    private static double Round(double value, int digits = 0) => Math.Round(value, digits, MidpointRounding.AwayFromZero);

    private static double Median(IReadOnlyList<double> values)
    {
        var sorted = values.Order().ToList();
        var mid = sorted.Count / 2;
        return sorted.Count % 2 == 1 ? sorted[mid] : (sorted[mid - 1] + sorted[mid]) / 2;
    }

    /// <summary>The raw numbers for one sprint, before any judgement is applied.</summary>
    private sealed record SprintFacts(
        Sprint Sprint,
        SprintPhase Phase,
        int DurationDays,
        int TaskCount,
        int UnestimatedTaskCount,
        int PlannedPoints,
        int CompletedPoints,
        int CompletedLatePoints,
        int ScopeAddedPoints,
        double? ElapsedRatio)
    {
        public double? CompletionRate => PlannedPoints > 0 ? (double)CompletedPoints / PlannedPoints : null;

        public double PointsPerDay => (double)CompletedPoints / DurationDays;

        public static SprintFacts From(Sprint sprint, DateTime utcNow)
        {
            var phase = sprint.HasEndedAt(utcNow) ? SprintPhase.Closed
                : sprint.IsActiveAt(utcNow) ? SprintPhase.Active
                : SprintPhase.Upcoming;

            var end = sprint.GetEndExclusiveUtc();
            var tasks = sprint.Tasks;
            var done = tasks.Where(t => t.Status == SprintTaskStatus.Done).ToList();

            // A task with no completion time predates tracking; give it the benefit of the doubt.
            bool FinishedInTime(SprintTask t) => phase != SprintPhase.Closed || t.CompletedAtUtc is null || t.CompletedAtUtc < end;

            var planningCutoff = sprint.StartDate.Date + PlanningGrace;

            double? elapsed = phase == SprintPhase.Active
                ? Math.Clamp((utcNow - sprint.StartDate.Date).TotalDays / sprint.GetDurationDays(), 0, 1)
                : null;

            return new SprintFacts(
                sprint,
                phase,
                sprint.GetDurationDays(),
                tasks.Count,
                tasks.Count(t => t.StoryPoints is null),
                tasks.Sum(Points),
                done.Where(FinishedInTime).Sum(Points),
                done.Where(t => !FinishedInTime(t)).Sum(Points),
                tasks.Where(t => t.CreatedAtUtc >= planningCutoff).Sum(Points),
                elapsed);
        }

        private static int Points(SprintTask t) => t.StoryPoints ?? 0;
    }
}
