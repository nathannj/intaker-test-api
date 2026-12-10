using TaskTrackingSystem.Domain.Entities;
using TaskTrackingSystem.Domain.Enums;

namespace TaskTrackingSystem.Application.Tests.Domain;

public class SprintTaskTests
{
    private static readonly DateTime Now = new(2026, 6, 15, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Moving_to_done_stamps_the_completion_time()
    {
        var task = new SprintTask { Status = SprintTaskStatus.InProgress };

        task.ChangeStatus(SprintTaskStatus.Done, Now);

        Assert.Equal(SprintTaskStatus.Done, task.Status);
        Assert.Equal(Now, task.CompletedAtUtc);
    }

    [Fact]
    public void Reopening_a_done_task_clears_the_completion_time()
    {
        var task = new SprintTask { Status = SprintTaskStatus.Done, CompletedAtUtc = Now.AddDays(-1) };

        task.ChangeStatus(SprintTaskStatus.InProgress, Now);

        Assert.Null(task.CompletedAtUtc);
    }

    [Fact]
    public void Dropping_a_done_task_back_into_done_keeps_the_original_completion_time()
    {
        var completed = Now.AddDays(-3);
        var task = new SprintTask { Status = SprintTaskStatus.Done, CompletedAtUtc = completed };

        task.ChangeStatus(SprintTaskStatus.Done, Now);

        Assert.Equal(completed, task.CompletedAtUtc);
    }
}
