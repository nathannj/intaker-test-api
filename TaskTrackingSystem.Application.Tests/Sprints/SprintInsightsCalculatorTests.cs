using TaskTrackingSystem.Application.Features.Sprints.DTOs;
using TaskTrackingSystem.Application.Features.Sprints.Insights;
using TaskTrackingSystem.Domain.Entities;
using TaskTrackingSystem.Domain.ReadModels;

namespace TaskTrackingSystem.Application.Tests.Sprints;

/// <summary>
/// The calculator works from per-sprint totals; which tasks count as on time or as scope added is decided by the
/// database query (SprintRepository.GetTaskTotalsByTeamIdAsync) and checked against the running API.
/// </summary>
public class SprintInsightsCalculatorTests
{
    private static readonly DateTime Now = new(2026, 6, 15, 12, 0, 0, DateTimeKind.Utc);
    private static readonly Guid TeamId = Guid.NewGuid();

    // ---- Builders ----

    /// <summary>A sprint from <paramref name="start"/> to <paramref name="end"/> inclusive (dates only, as the UI sends them).</summary>
    private static SprintTaskTotals Sprint(
        string name, DateTime start, DateTime end,
        int planned, int done = 0, int? doneByEnd = null, int scopeAdded = 0, int tasks = 1, int unestimated = 0) =>
        new(
            new Sprint { Id = Guid.NewGuid(), Name = name, StartDate = start, EndDate = end, TeamId = TeamId },
            tasks, unestimated, planned, done, doneByEnd ?? done, scopeAdded);

    /// <summary>A finished 10-day sprint ending <paramref name="weeksAgo"/> weeks before <see cref="Now"/>.</summary>
    private static SprintTaskTotals ClosedSprint(string name, int weeksAgo, int planned, int completed)
    {
        var end = Now.Date.AddDays(-7 * weeksAgo);
        return Sprint(name, end.AddDays(-9), end, planned, completed);
    }

    private static SprintInsightsDto Calculate(params SprintTaskTotals[] sprints) =>
        SprintInsightsCalculator.Calculate(TeamId, "Team", sprints, Now);

    private static SprintInsightDto Row(SprintInsightsDto result, string name) => result.Sprints.Single(s => s.Name == name);

    // ---- Per-sprint numbers ----

    [Fact]
    public void Closed_sprint_counts_only_work_finished_by_the_end_date()
    {
        var sprint = Sprint("S1", new DateTime(2026, 5, 1), new DateTime(2026, 5, 14), planned: 16, done: 8, doneByEnd: 5);

        var row = Row(Calculate(sprint), "S1");

        Assert.Equal("Closed", row.Phase);
        Assert.Equal(14, row.DurationDays);
        Assert.Equal(5, row.CompletedPoints);
        Assert.Equal(3, row.CompletedLatePoints);
        Assert.Equal(0.313, row.CompletionRate);
    }

    [Fact]
    public void Active_sprint_counts_everything_done_so_far()
    {
        // Lateness only exists once a sprint has ended.
        var sprint = Sprint("Now", Now.Date.AddDays(-3), Now.Date.AddDays(10), planned: 20, done: 8, doneByEnd: 0);

        var row = Row(Calculate(sprint), "Now");

        Assert.Equal(8, row.CompletedPoints);
        Assert.Equal(0, row.CompletedLatePoints);
    }

    [Fact]
    public void Task_and_scope_totals_are_passed_through()
    {
        var sprint = Sprint("S1", Now.Date.AddDays(2), Now.Date.AddDays(15), planned: 13, scopeAdded: 8, tasks: 4, unestimated: 1);

        var row = Row(Calculate(sprint), "S1");

        Assert.Equal(4, row.TaskCount);
        Assert.Equal(1, row.UnestimatedTaskCount);
        Assert.Equal(8, row.ScopeAddedPoints);
    }

    [Fact]
    public void Sprint_with_nothing_estimated_has_no_verdict()
    {
        var sprint = Sprint("S1", Now.Date.AddDays(2), Now.Date.AddDays(15), planned: 0, tasks: 2, unestimated: 2);

        var row = Row(Calculate(sprint), "S1");

        Assert.Null(row.CompletionRate);
        Assert.Equal("NotEnoughData", row.Health);
    }

    [Fact]
    public void Sprints_are_returned_oldest_first()
    {
        var result = Calculate(
            ClosedSprint("Newer", 2, planned: 10, completed: 10),
            ClosedSprint("Older", 6, planned: 10, completed: 10));

        Assert.Equal(new[] { "Older", "Newer" }, result.Sprints.Select(s => s.Name));
    }

    // ---- Capacity baseline ----

    [Fact]
    public void Baseline_needs_at_least_two_finished_sprints()
    {
        var result = Calculate(ClosedSprint("S1", 2, planned: 20, completed: 20));

        Assert.Null(result.Baseline);
    }

    [Fact]
    public void Baseline_is_the_median_points_per_day_so_sprint_lengths_are_comparable()
    {
        // 10-day sprints completing 10, 20 and 40 points: 1, 2 and 4 points per day.
        var result = Calculate(
            ClosedSprint("S1", 6, planned: 10, completed: 10),
            ClosedSprint("S2", 4, planned: 40, completed: 40),
            ClosedSprint("S3", 2, planned: 20, completed: 20));

        Assert.NotNull(result.Baseline);
        Assert.Equal(2, result.Baseline!.MedianPointsPerDay);
        Assert.Equal(1, result.Baseline.MinPointsPerDay);
        Assert.Equal(4, result.Baseline.MaxPointsPerDay);
        Assert.Equal(3, result.Baseline.SprintsConsidered);
    }

    [Fact]
    public void Baseline_uses_only_the_most_recent_five_finished_sprints()
    {
        var result = Calculate(
            ClosedSprint("Ancient", 14, planned: 100, completed: 100),
            ClosedSprint("S1", 10, planned: 20, completed: 20),
            ClosedSprint("S2", 8, planned: 20, completed: 20),
            ClosedSprint("S3", 6, planned: 20, completed: 20),
            ClosedSprint("S4", 4, planned: 20, completed: 20),
            ClosedSprint("S5", 2, planned: 20, completed: 20));

        Assert.Equal(5, result.Baseline!.SprintsConsidered);
        Assert.Equal(2, result.Baseline.MaxPointsPerDay);
    }

    [Fact]
    public void Sprints_without_estimates_do_not_drag_the_baseline_to_zero()
    {
        var unestimated = Sprint("Old", Now.Date.AddDays(-60), Now.Date.AddDays(-51), planned: 0, tasks: 3, unestimated: 3);

        var result = Calculate(
            unestimated,
            ClosedSprint("S1", 4, planned: 20, completed: 20),
            ClosedSprint("S2", 2, planned: 20, completed: 20));

        Assert.Equal(2, result.Baseline!.MedianPointsPerDay);
        Assert.Equal(2, result.Baseline.SprintsConsidered);
    }

    [Fact]
    public void A_past_sprint_is_judged_only_against_sprints_that_finished_before_it_started()
    {
        var result = Calculate(
            ClosedSprint("S1", 6, planned: 20, completed: 20),
            ClosedSprint("S2", 4, planned: 20, completed: 20),
            ClosedSprint("S3", 2, planned: 60, completed: 60));

        Assert.Null(Row(result, "S1").SuggestedPoints);       // nothing before it
        Assert.Null(Row(result, "S2").SuggestedPoints);       // only one sprint before it
        Assert.Equal(20, Row(result, "S3").SuggestedPoints);  // S1 and S2, not S3's own 60
    }

    // ---- Health ----

    [Fact]
    public void Upcoming_sprint_planned_well_above_typical_capacity_is_overcommitted()
    {
        var upcoming = Sprint("Next", Now.Date.AddDays(3), Now.Date.AddDays(12), planned: 30); // 10 days, typical 20

        var result = Calculate(
            ClosedSprint("S1", 4, planned: 20, completed: 20),
            ClosedSprint("S2", 2, planned: 20, completed: 20),
            upcoming);

        var row = Row(result, "Next");
        Assert.Equal("Upcoming", row.Phase);
        Assert.Equal(20, row.SuggestedPoints);
        Assert.Equal("Overcommitted", row.Health);
        Assert.Contains("50% above", row.HealthReason);
    }

    [Fact]
    public void Large_overruns_are_described_as_a_multiple()
    {
        var upcoming = Sprint("Next", Now.Date.AddDays(3), Now.Date.AddDays(12), planned: 60);

        var result = Calculate(
            ClosedSprint("S1", 4, planned: 20, completed: 20),
            ClosedSprint("S2", 2, planned: 20, completed: 20),
            upcoming);

        Assert.Contains("3x the team's typical ~20", Row(result, "Next").HealthReason);
    }

    [Fact]
    public void Upcoming_sprint_within_capacity_is_healthy()
    {
        var upcoming = Sprint("Next", Now.Date.AddDays(3), Now.Date.AddDays(12), planned: 22);

        var result = Calculate(
            ClosedSprint("S1", 4, planned: 20, completed: 20),
            ClosedSprint("S2", 2, planned: 20, completed: 20),
            upcoming);

        Assert.Equal("Healthy", Row(result, "Next").Health);
    }

    [Fact]
    public void Upcoming_sprint_without_history_says_so_rather_than_guessing()
    {
        var upcoming = Sprint("Next", Now.Date.AddDays(3), Now.Date.AddDays(12), planned: 50);

        var row = Row(Calculate(upcoming), "Next");

        Assert.Equal("NotEnoughData", row.Health);
        Assert.Null(row.SuggestedPoints);
    }

    [Fact]
    public void Active_sprint_far_behind_the_clock_is_at_risk()
    {
        // 10-day sprint, 6.5 days in (65% of time), 2 of 20 points done (10%).
        var active = Sprint("Now", Now.Date.AddDays(-6), Now.Date.AddDays(3), planned: 20, done: 2);

        var row = Row(Calculate(active), "Now");

        Assert.Equal("Active", row.Phase);
        Assert.Equal("AtRisk", row.Health);
        Assert.Equal(0.65, row.ElapsedRatio);
    }

    [Fact]
    public void Active_sprint_keeping_pace_is_healthy()
    {
        var active = Sprint("Now", Now.Date.AddDays(-6), Now.Date.AddDays(3), planned: 20, done: 10);

        Assert.Equal("Healthy", Row(Calculate(active), "Now").Health);
    }

    [Fact]
    public void Sprint_is_still_active_on_its_last_day()
    {
        var active = Sprint("Now", Now.Date.AddDays(-9), Now.Date, planned: 5);

        Assert.Equal("Active", Row(Calculate(active), "Now").Phase);
    }

    [Theory]
    [InlineData(20, 15, "Healthy")]        // 75% delivered
    [InlineData(20, 10, "UnderDelivered")] // 50% delivered, plan was in line with capacity
    [InlineData(40, 20, "Overcommitted")]  // 50% delivered, plan was double the typical 20
    public void Closed_sprint_health_reflects_delivery_and_plan(int planned, int completed, string expected)
    {
        var result = Calculate(
            ClosedSprint("S1", 6, planned: 20, completed: 20),
            ClosedSprint("S2", 4, planned: 20, completed: 20),
            ClosedSprint("S3", 2, planned: planned, completed: completed));

        Assert.Equal(expected, Row(result, "S3").Health);
    }

    // ---- Trend ----

    [Fact]
    public void Trend_needs_at_least_four_finished_sprints()
    {
        var result = Calculate(
            ClosedSprint("S1", 6, planned: 20, completed: 10),
            ClosedSprint("S2", 4, planned: 20, completed: 15),
            ClosedSprint("S3", 2, planned: 20, completed: 20));

        Assert.Equal("NotEnoughData", result.Trend.Direction);
    }

    [Fact]
    public void Trend_compares_recent_delivery_with_the_sprints_before()
    {
        var result = Calculate(
            ClosedSprint("S1", 8, planned: 20, completed: 10),  // 50%
            ClosedSprint("S2", 6, planned: 20, completed: 12),  // 60%
            ClosedSprint("S3", 4, planned: 20, completed: 18),  // 90%
            ClosedSprint("S4", 2, planned: 20, completed: 20)); // 100%

        Assert.Equal("Improving", result.Trend.Direction);
        Assert.Equal(2, result.Trend.SprintsPerWindow);
        Assert.Equal(0.95, result.Trend.RecentCompletionRate);
        Assert.Equal(0.55, result.Trend.PreviousCompletionRate);
    }

    [Fact]
    public void Small_changes_in_delivery_are_reported_as_stable()
    {
        var result = Calculate(
            ClosedSprint("S1", 8, planned: 20, completed: 16),
            ClosedSprint("S2", 6, planned: 20, completed: 17),
            ClosedSprint("S3", 4, planned: 20, completed: 17),
            ClosedSprint("S4", 2, planned: 20, completed: 18));

        Assert.Equal("Stable", result.Trend.Direction);
    }
}
