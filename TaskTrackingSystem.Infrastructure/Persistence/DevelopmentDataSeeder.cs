using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using TaskTrackingSystem.Domain.Entities;
using TaskTrackingSystem.Domain.Enums;

namespace TaskTrackingSystem.Infrastructure.Persistence;

/// <summary>
/// Demo data for local development only. Runs after migrations when the app is in the Development environment.
/// <para>
/// Migrations must stay safe to run against production, where the <see cref="DataSeeder"/> demo rows may not
/// exist (or may have been edited by real users). Anything that only exists to make the local demo look
/// realistic belongs here instead of in <c>HasData</c>, so it never becomes part of a migration.
/// </para>
/// Every step is idempotent: it only fills in data that is still missing, so restarting the API is safe.
/// </summary>
public static class DevelopmentDataSeeder
{
    public static async Task SeedAsync(ApplicationDbContext db, ILogger logger, CancellationToken cancellationToken = default)
    {
        await SeedStoryPointsAsync(db, logger, cancellationToken);
        await AlignSeededCompletionDatesAsync(db, logger, cancellationToken);
        await SeedSprintHistoryAsync(db, logger, cancellationToken);
    }

    // ---------------------------------------------------------------------------------------------
    // 1. Story point estimates for the tasks created by DataSeeder
    // ---------------------------------------------------------------------------------------------

    /// <summary>Keyed by the numeric suffix of the seeded task id.</summary>
    private static readonly IReadOnlyDictionary<int, int> SeedTaskStoryPoints = new Dictionary<int, int>
    {
        [1] = 8, [2] = 5, [3] = 13, [4] = 3, [6] = 2, [7] = 5, [8] = 8, [9] = 3, [10] = 13, [12] = 5,
        [13] = 2, [15] = 21, [16] = 3, [17] = 5, [18] = 8, [20] = 1, [21] = 13, [22] = 8, [23] = 5, [24] = 1,
        [25] = 13, [26] = 3, [28] = 5, [29] = 40, [31] = 2, [32] = 13, [33] = 8, [34] = 5, [36] = 3, [37] = 5,
        [38] = 8, [39] = 3, [40] = 2, [42] = 5, [43] = 8, [44] = 1, [45] = 13, [47] = 5, [48] = 2, [49] = 3,
        [51] = 5, [52] = 8, [53] = 3, [54] = 2, [55] = 5, [57] = 1, [58] = 13, [59] = 8, [60] = 5, [61] = 3,
        [62] = 13, [64] = 21, [65] = 2, [66] = 3, [67] = 1,
        // Ids 5, 11, 14, 19, 27, 30, 35, 41, 46, 50, 56 and 63 are deliberately left unestimated.
    };

    /// <summary>DataSeeder creates tasks d0000001-...-000000000001 to ...067.</summary>
    private const int SeededTaskCount = 67;

    private static Guid SeedTaskId(int suffix) => Guid.Parse($"d0000001-0000-0000-0000-{suffix:D12}");

    private static async Task SeedStoryPointsAsync(ApplicationDbContext db, ILogger logger, CancellationToken cancellationToken)
    {
        var ids = SeedTaskStoryPoints.Keys.Select(SeedTaskId).ToList();
        var tasks = await db.SprintTasks.Where(t => ids.Contains(t.Id)).ToListAsync(cancellationToken);

        // If any seeded task already has an estimate, this step has run before (or a developer has been
        // editing estimates); don't overwrite their changes.
        if (tasks.Count == 0 || tasks.Any(t => t.StoryPoints.HasValue))
            return;

        foreach (var task in tasks)
            task.StoryPoints = SeedTaskStoryPoints[int.Parse(task.Id.ToString()[^12..])];

        await db.SaveChangesAsync(cancellationToken);
        logger.LogInformation("Development seed: added story points to {Count} demo tasks", tasks.Count);
    }

    // ---------------------------------------------------------------------------------------------
    // 2. Completion dates for seeded Done tasks
    // ---------------------------------------------------------------------------------------------

    /// <summary>
    /// The AddTaskCompletedAt backfill can only use a row's created/updated time. The seeded tasks were all
    /// created on one day, before most of their sprints began, so move those dates inside each sprint.
    /// </summary>
    private static async Task AlignSeededCompletionDatesAsync(ApplicationDbContext db, ILogger logger, CancellationToken cancellationToken)
    {
        var seededIds = Enumerable.Range(1, SeededTaskCount).Select(SeedTaskId).ToList();
        var seeded = await db.SprintTasks
            .Include(t => t.Sprint)
            .Where(t => seededIds.Contains(t.Id) && t.Status == SprintTaskStatus.Done)
            .ToListAsync(cancellationToken);

        var outside = seeded
            .Where(t => t.CompletedAtUtc is null
                        || t.CompletedAtUtc < t.Sprint.StartDate.Date
                        || t.CompletedAtUtc >= t.Sprint.GetEndExclusiveUtc())
            .ToList();

        foreach (var task in outside)
        {
            // Roughly two thirds of the way through the sprint.
            var completedAt = task.Sprint.StartDate.Date.AddDays(task.Sprint.GetDurationDays() * 2 / 3).AddHours(15);
            await db.SprintTasks
                .Where(t => t.Id == task.Id)
                .ExecuteUpdateAsync(s => s.SetProperty(t => t.CompletedAtUtc, completedAt), cancellationToken);
        }

        if (outside.Count > 0)
            logger.LogInformation("Development seed: moved completion dates of {Count} demo tasks inside their sprints", outside.Count);
    }

    // ---------------------------------------------------------------------------------------------
    // 3. A sprint history for Data & Analytics, relative to today
    // ---------------------------------------------------------------------------------------------

    private static readonly Guid TeamDataAnalytics = Guid.Parse("a0000001-0000-0000-0000-000000000001");

    // Data & Analytics members: Felix, Elena, Kira, Iris.
    private static readonly Guid[] TeamMembers =
    {
        Guid.Parse("b0000001-0000-0000-0000-000000000010"),
        Guid.Parse("b0000001-0000-0000-0000-000000000011"),
        Guid.Parse("b0000001-0000-0000-0000-000000000012"),
        Guid.Parse("b0000001-0000-0000-0000-000000000013"),
    };

    /// <param name="DoneOnDay">Day of the sprint (0 = first day) the task was finished; past the last day means late.</param>
    /// <param name="AddedOnDay">Day of the sprint the task was created; above 0 means scope added mid-sprint.</param>
    private sealed record DemoTask(string Title, int? Points, SprintTaskStatus Status, int? DoneOnDay = null, int AddedOnDay = 0);

    /// <param name="StartOffset">Start date relative to today, in days. Every demo sprint lasts two weeks (14 days).</param>
    private sealed record DemoSprint(int Number, int StartOffset, DemoTask[] Tasks);

    private const SprintTaskStatus ToDo = SprintTaskStatus.ToDo;
    private const SprintTaskStatus InProgress = SprintTaskStatus.InProgress;
    private const SprintTaskStatus Done = SprintTaskStatus.Done;

    /// <summary>
    /// The story told by the demo: delivery was poor early on (Nova 1-5), improves steadily (Nova 6-8),
    /// the current sprint is on pace (Nova 9), and the next sprint is planned well above capacity (Nova 10).
    /// </summary>
    private static readonly DemoSprint[] History =
    {
        new(5, -62, new DemoTask[]
        {
            new("Backfill event warehouse", 8, Done, 9),
            new("Add GDPR deletion job", 5, Done, 12),
            new("Profile slow dashboard queries", 5, Done, 6),
            new("Build attribution model v1", 8, InProgress),
            new("Data contract for orders feed", 3, Done, 16),
            new("Investigate null revenue rows", 1, ToDo),
        }),
        new(6, -48, new DemoTask[]
        {
            new("Finish attribution model v1", 8, Done, 10),
            new("Refresh churn features", 5, Done, 8),
            new("Dashboard caching layer", 5, Done, 12),
            new("Self-serve metrics catalogue", 5, InProgress),
            new("Hotfix: duplicate sessions", 3, Done, 5, AddedOnDay: 4),
            new("Exec KPI export", 2, ToDo, AddedOnDay: 6),
        }),
        new(7, -34, new DemoTask[]
        {
            new("Ship self-serve metrics catalogue", 5, Done, 7),
            new("Automate retention cohorts", 8, Done, 11),
            new("Raise dbt test coverage to 80%", 5, Done, 12),
            new("Anomaly alerts for revenue", 5, Done, 13),
            new("Forecasting spike", 3, InProgress),
        }),
        new(8, -20, new DemoTask[]
        {
            new("Forecasting model v1", 8, Done, 10),
            new("Upgrade Airflow to v2", 8, Done, 12),
            new("Customer 360 view", 5, Done, 9),
            new("Data quality scorecard", 3, Done, 5),
            new("Clean up legacy views", 1, Done, 13),
            new("Document data lineage", 2, ToDo),
        }),
        new(9, -6, new DemoTask[]
        {
            new("Forecast accuracy dashboard", 5, Done, 3),
            new("Streaming ingestion proof of concept", 8, InProgress),
            new("PII scanner for new tables", 5, Done, 5),
            new("Warehouse cost report", 3, InProgress),
            new("Onboard marketing data source", 5, ToDo),
        }),
        new(10, 8, new DemoTask[]
        {
            new("Streaming ingestion to production", 13, ToDo),
            new("Real-time revenue dashboard", 8, ToDo),
            new("Recommendation model v1", 13, ToDo),
            new("Archive cold partitions", 3, ToDo),
            new("Quarterly data review", 2, ToDo),
            new("Explore LLM tagging of support tickets", null, ToDo),
        }),
    };

    private static Guid DemoSprintId(int number) => Guid.Parse($"e0000001-0000-0000-0000-{number:D12}");

    private static Guid DemoTaskId(int sprintNumber, int index) => Guid.Parse($"e0000002-0000-0000-{sprintNumber:D4}-{index:D12}");

    private static async Task SeedSprintHistoryAsync(ApplicationDbContext db, ILogger logger, CancellationToken cancellationToken)
    {
        var teamExists = await db.Teams.AnyAsync(t => t.Id == TeamDataAnalytics, cancellationToken);
        var alreadySeeded = await db.Sprints.AnyAsync(s => s.Id == DemoSprintId(History[0].Number), cancellationToken);
        if (!teamExists || alreadySeeded)
            return;

        var today = DateTime.UtcNow.Date;
        var timestamps = new List<(Guid TaskId, DateTime CreatedAt, DateTime? CompletedAt)>();

        foreach (var demo in History)
        {
            var start = today.AddDays(demo.StartOffset);
            var sprint = new Sprint
            {
                Id = DemoSprintId(demo.Number),
                Name = $"Sprint Nova {demo.Number}",
                StartDate = start,
                EndDate = start.AddDays(13),
                TeamId = TeamDataAnalytics,
            };
            db.Sprints.Add(sprint);

            for (var i = 0; i < demo.Tasks.Length; i++)
            {
                var t = demo.Tasks[i];
                var task = new SprintTask
                {
                    Id = DemoTaskId(demo.Number, i + 1),
                    Title = t.Title,
                    Status = t.Status,
                    StoryPoints = t.Points,
                    SprintId = sprint.Id,
                    AssigneeId = t.Status == ToDo ? null : TeamMembers[i % TeamMembers.Length],
                    CreatedByUserId = TeamMembers[(i + 1) % TeamMembers.Length],
                };
                db.SprintTasks.Add(task);

                // Planned tasks are created the day before the sprint starts (planning); others mid-sprint.
                var createdAt = t.AddedOnDay > 0 ? start.AddDays(t.AddedOnDay).AddHours(10) : start.AddDays(-1).AddHours(14);
                DateTime? completedAt = t.DoneOnDay is { } day ? start.AddDays(day).AddHours(16) : null;
                timestamps.Add((task.Id, createdAt, completedAt));
            }
        }

        await db.SaveChangesAsync(cancellationToken);

        // The auditing interceptor stamps CreatedAtUtc with "now" on insert. Write the historical timestamps
        // directly, which bypasses it, so the history reads as if it really happened over the past weeks.
        foreach (var (taskId, createdAt, completedAt) in timestamps)
        {
            await db.SprintTasks
                .Where(t => t.Id == taskId)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(t => t.CreatedAtUtc, createdAt)
                    .SetProperty(t => t.CompletedAtUtc, completedAt), cancellationToken);
        }

        logger.LogInformation("Development seed: added {Count} demo sprints for Data & Analytics", History.Length);
    }
}
