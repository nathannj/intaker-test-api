using TaskTrackingSystem.Application.Features.Sprints.DTOs;
using TaskTrackingSystem.Application.Features.Sprints.Insights;
using TaskTrackingSystem.Domain.Entities;
using TaskTrackingSystem.Domain.Enums;

namespace TaskTrackingSystem.Application.Tests.Sprints;

public class SprintInsightsCalculatorTests
{
    private static readonly DateTime Now = new(2026, 6, 15, 12, 0, 0, DateTimeKind.Utc);
    private static readonly Guid TeamId = Guid.NewGuid();

    // ---- Builders ----

    /// <summary>A sprint from <paramref name="start"/> to <paramref name="end"/> inclusive (dates only, as the UI sends them).</summary>
    private static Sprint Sprint(string name, DateTime start, DateTime end, params SprintTask[] tasks)
    {
        var sprint = new Sprint { Id = Guid.NewGuid(), Name = name, StartDate = start, EndDate = end, TeamId = TeamId };
        foreach (var task in tasks)
        {
            task.SprintId = sprint.Id;
            task.CreatedAtUtc = task.CreatedAtUtc == default ? start : task.CreatedAtUtc;
            sprint.Tasks.Add(task);
        }
        return sprint;
    }

    private static SprintTask Task(int? points, SprintTaskStatus status = SprintTaskStatus.ToDo, DateTime? completedAt = null, DateTime? createdAt = null) =>
        new()
        {
            Id = Guid.NewGuid(),
            Title = "Task",
            StoryPoints = points,
            Status = status,
            CompletedAtUtc = completedAt,
            CreatedAtUtc = createdAt ?? default,
        };

    private static SprintTask Done(int points, DateTime completedAt) => Task(points, SprintTaskStatus.Done, completedAt);

    /// <summary>A finished 10-day sprint ending <paramref name="weeksAgo"/> weeks before <see cref="Now"/>, with the given points planned and done.</summary>
    private static Sprint ClosedSprint(string name, int weeksAgo, int planned, int completed)
    {
        var end = Now.Date.AddDays(-7 * weeksAgo);
        var start = end.AddDays(-9);
        var tasks = new List<SprintTask> { Done(completed, end) };
        if (planned > completed) tasks.Add(Task(planned - completed, SprintTaskStatus.InProgress));
        return Sprint(name, start, end, tasks.ToArray());
    }

    private static SprintInsightsDto Calculate(params Sprint[] sprints) =>
        SprintInsightsCalculator.Calculate(TeamId, "Team", sprints, Now);

    private static SprintInsightDto Row(SprintInsightsDto result, string name) => result.Sprints.Single(s => s.Name == name);

    // ---- Per-sprint numbers ----

    [Fact]
    public void Closed_sprint_counts_only_work_finished_by_the_end_date()
    {
        var start = new DateTime(2026, 5, 1);
        var end = new DateTime(2026, 5, 14);
        var sprint = Sprint("S1", start, end,
            Done(5, end.AddHours(18)),          // last day still counts: the end date is inclusive
            Done(3, end.AddDays(2)),            // finished after the sprint
            Task(8, SprintTaskStatus.InProgress));

        var row = Row(Calculate(sprint), "S1");

        Assert.Equal("Closed", row.Phase);
        Assert.Equal(14, row.DurationDays);
        Assert.Equal(16, row.PlannedPoints);
        Assert.Equal(5, row.CompletedPoints);
        Assert.Equal(3, row.CompletedLatePoints);
        Assert.Equal(0.313, row.CompletionRate);
    }

    [Fact]
    public void Tasks_added_after_the_first_day_count_as_scope_added()
    {
        var start = new DateTime(2026, 5, 1);
        var sprint = Sprint("S1", start, start.AddDays(13),
            Task(5, createdAt: start.AddHours(20)),  // planning on day one
            Task(8, createdAt: start.AddDays(3)));   // added mid-sprint

        var row = Row(Calculate(sprint), "S1");

        Assert.Equal(13, row.PlannedPoints);
        Assert.Equal(8, row.ScopeAddedPoints);
    }

    [Fact]
    public void Unestimated_tasks_are_counted_but_add_no_points()
    {
        var sprint = Sprint("S1", Now.Date.AddDays(2), Now.Date.AddDays(15), Task(null), Task(null));

        var row = Row(Calculate(sprint), "S1");

        Assert.Equal(2, row.UnestimatedTaskCount);
        Assert.Equal(0, row.PlannedPoints);
        Assert.Null(row.CompletionRate);
        Assert.Equal("NotEnoughData", row.Health);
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
    public void Sprints_without_estimates_do_not_drag_the_baseline_to_zero()
    {
        var unestimated = Sprint("Old", Now.Date.AddDays(-60), Now.Date.AddDays(-51), Task(null, SprintTaskStatus.Done, Now.Date.AddDays(-52)));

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
        var upcoming = Sprint("Next", Now.Date.AddDays(3), Now.Date.AddDays(12), Task(30)); // 10 days, typical 20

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
    public void Upcoming_sprint_within_capacity_is_healthy()
    {
        var upcoming = Sprint("Next", Now.Date.AddDays(3), Now.Date.AddDays(12), Task(22));

        var result = Calculate(
            ClosedSprint("S1", 4, planned: 20, completed: 20),
            ClosedSprint("S2", 2, planned: 20, completed: 20),
            upcoming);

        Assert.Equal("Healthy", Row(result, "Next").Health);
    }

    [Fact]
    public void Upcoming_sprint_without_history_says_so_rather_than_guessing()
    {
        var upcoming = Sprint("Next", Now.Date.AddDays(3), Now.Date.AddDays(12), Task(50));

        var row = Row(Calculate(upcoming), "Next");

        Assert.Equal("NotEnoughData", row.Health);
        Assert.Null(row.SuggestedPoints);
    }

    [Fact]
    public void Active_sprint_far_behind_the_clock_is_at_risk()
    {
        // 10-day sprint, 6 days in (60% of time), 2 of 20 points done (10%).
        var active = Sprint("Now", Now.Date.AddDays(-6), Now.Date.AddDays(3),
            Done(2, Now.AddDays(-1)), Task(18, SprintTaskStatus.InProgress));

        var row = Row(Calculate(active), "Now");

        Assert.Equal("Active", row.Phase);
        Assert.Equal("AtRisk", row.Health);
        Assert.Equal(0.65, row.ElapsedRatio);
    }

    [Fact]
    public void Active_sprint_keeping_pace_is_healthy()
    {
        var active = Sprint("Now", Now.Date.AddDays(-6), Now.Date.AddDays(3),
            Done(10, Now.AddDays(-1)), Task(10, SprintTaskStatus.InProgress));

        Assert.Equal("Healthy", Row(Calculate(active), "Now").Health);
    }

    [Fact]
    public void Sprint_is_still_active_on_its_last_day()
    {
        var active = Sprint("Now", Now.Date.AddDays(-9), Now.Date, Task(5));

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
