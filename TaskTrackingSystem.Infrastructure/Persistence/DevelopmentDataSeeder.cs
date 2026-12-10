using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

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
    /// <summary>Story point estimates for the tasks created by <see cref="DataSeeder"/>, keyed by task id suffix.</summary>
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

    public static async Task SeedAsync(ApplicationDbContext db, ILogger logger, CancellationToken cancellationToken = default)
    {
        await SeedStoryPointsAsync(db, logger, cancellationToken);
    }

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
}
