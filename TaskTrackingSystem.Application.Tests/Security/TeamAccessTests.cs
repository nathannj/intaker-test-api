using TaskTrackingSystem.Application.Common;
using TaskTrackingSystem.Application.Common.Exceptions;
using TaskTrackingSystem.Application.Common.Security;
using TaskTrackingSystem.Application.Features.Tasks.Commands.DeleteTask;
using TaskTrackingSystem.Application.Features.Tasks.Commands.UpdateTask;
using TaskTrackingSystem.Application.Features.Teams.DTOs;
using TaskTrackingSystem.Application.Features.Teams.Queries.GetTeamMembers;
using TaskTrackingSystem.Application.Tests.Fakes;
using TaskTrackingSystem.Domain.Entities;
using TaskTrackingSystem.Domain.Enums;

namespace TaskTrackingSystem.Application.Tests.Security;

/// <summary>
/// Admins can reach every team's resources; Members only their own team's.
/// Another team's resources look exactly like missing ones (404), so their IDs are not confirmed to exist.
/// </summary>
public class TeamAccessTests
{
    private static readonly Guid TeamA = Guid.NewGuid();
    private static readonly Guid TeamB = Guid.NewGuid();

    private readonly FakeUserRepository _users = new();
    private readonly FakeSprintRepository _sprints = new();
    private readonly FakeSprintTaskRepository _tasks = new();
    private readonly FakeTeamRepository _teams = new();

    private readonly User _admin;
    private readonly User _memberA;
    private readonly User _memberB;
    private readonly User _unassigned;
    private readonly Sprint _sprintB;
    private readonly SprintTask _taskB;

    public TeamAccessTests()
    {
        _admin = AddUser(TeamRole.Admin, teamId: null);
        _memberA = AddUser(TeamRole.Member, TeamA);
        _memberB = AddUser(TeamRole.Member, TeamB);
        _unassigned = AddUser(TeamRole.Member, teamId: null);

        _teams.Items.Add(new Team { Id = TeamA, Name = "A", Members = { _memberA } });
        _teams.Items.Add(new Team { Id = TeamB, Name = "B", Members = { _memberB } });

        _sprintB = new Sprint { Id = Guid.NewGuid(), Name = "B sprint", TeamId = TeamB };
        _sprints.Items.Add(_sprintB);

        _taskB = new SprintTask { Id = Guid.NewGuid(), Title = "B task", SprintId = _sprintB.Id };
        _tasks.Items.Add(_taskB);
    }

    private User AddUser(TeamRole role, Guid? teamId)
    {
        var user = new User { Id = Guid.NewGuid(), Email = $"{Guid.NewGuid()}@example.com", Role = role, TeamId = teamId };
        _users.Items.Add(user);
        return user;
    }

    private TeamAccessGuard GuardFor(User user) => new(new FakeCurrentUser(_users, user), _users, _sprints);

    [Fact]
    public async Task Admin_can_access_every_team()
    {
        var guard = GuardFor(_admin);

        Assert.True(await guard.CanAccessTeamAsync(TeamA));
        Assert.True(await guard.CanAccessTeamAsync(TeamB));
    }

    [Fact]
    public async Task Member_can_access_only_their_own_team()
    {
        var guard = GuardFor(_memberA);

        Assert.True(await guard.CanAccessTeamAsync(TeamA));
        Assert.False(await guard.CanAccessTeamAsync(TeamB));
    }

    [Fact]
    public async Task Member_without_a_team_can_access_no_team()
    {
        Assert.False(await GuardFor(_unassigned).CanAccessTeamAsync(TeamA));
    }

    [Fact]
    public async Task Team_membership_is_read_live_so_moving_a_user_takes_effect_immediately()
    {
        var guard = GuardFor(_memberA);
        _memberA.TeamId = TeamB;

        Assert.False(await guard.CanAccessTeamAsync(TeamA));
        Assert.True(await guard.CanAccessTeamAsync(TeamB));
    }

    [Fact]
    public async Task Another_teams_task_is_reported_as_not_found()
    {
        await Assert.ThrowsAsync<NotFoundException>(() => GuardFor(_memberA).EnsureCanAccessTaskAsync(_taskB));
    }

    [Fact]
    public async Task Task_access_returns_the_owning_team_for_its_members_and_admins()
    {
        Assert.Equal(TeamB, await GuardFor(_memberB).EnsureCanAccessTaskAsync(_taskB));
        Assert.Equal(TeamB, await GuardFor(_admin).EnsureCanAccessTaskAsync(_taskB));
    }

    [Fact]
    public async Task Unassigned_task_needs_no_assignee_check()
    {
        await GuardFor(_memberB).EnsureAssigneeIsTeamMemberAsync(null, TeamB);
    }

    [Fact]
    public async Task Assignee_from_the_sprints_team_is_accepted()
    {
        await GuardFor(_memberB).EnsureAssigneeIsTeamMemberAsync(_memberB.Id, TeamB);
    }

    [Fact]
    public async Task Assignee_from_another_team_is_rejected_even_for_admins()
    {
        var ex = await Assert.ThrowsAsync<ValidationException>(
            () => GuardFor(_admin).EnsureAssigneeIsTeamMemberAsync(_memberA.Id, TeamB));

        Assert.Contains("AssigneeId", ex.Errors.Keys);
    }

    [Fact]
    public async Task Unknown_assignee_is_a_validation_error_not_a_server_error()
    {
        await Assert.ThrowsAsync<ValidationException>(
            () => GuardFor(_memberB).EnsureAssigneeIsTeamMemberAsync(Guid.NewGuid(), TeamB));
    }

    [Fact]
    public async Task Editing_a_task_keeps_an_existing_out_of_team_assignee()
    {
        _taskB.AssigneeId = _admin.Id; // seed data has tasks like this
        var handler = new UpdateTaskCommandHandler(_tasks, new FakeUnitOfWork(), GuardFor(_memberB));

        await handler.Handle(new UpdateTaskCommand(_taskB.Id, "Renamed", null, _admin.Id), default);

        Assert.Equal("Renamed", _taskB.Title);
    }

    [Fact]
    public async Task Editing_a_task_rejects_a_new_out_of_team_assignee()
    {
        var handler = new UpdateTaskCommandHandler(_tasks, new FakeUnitOfWork(), GuardFor(_memberB));

        await Assert.ThrowsAsync<ValidationException>(
            () => handler.Handle(new UpdateTaskCommand(_taskB.Id, "Renamed", null, _memberA.Id), default));
        Assert.Equal("B task", _taskB.Title);
    }

    [Fact]
    public async Task Member_cannot_delete_another_teams_task()
    {
        var unitOfWork = new FakeUnitOfWork();
        var handler = new DeleteTaskCommandHandler(_tasks, unitOfWork, new FakeCache(), GuardFor(_memberA));

        await Assert.ThrowsAsync<NotFoundException>(() => handler.Handle(new DeleteTaskCommand(_taskB.Id), default));

        Assert.Contains(_taskB, _tasks.Items);
        Assert.Equal(0, unitOfWork.SaveCount);
    }

    [Fact]
    public async Task Admin_can_delete_any_teams_task()
    {
        var handler = new DeleteTaskCommandHandler(_tasks, new FakeUnitOfWork(), new FakeCache(), GuardFor(_admin));

        await handler.Handle(new DeleteTaskCommand(_taskB.Id), default);

        Assert.DoesNotContain(_taskB, _tasks.Items);
    }

    [Fact]
    public async Task Cached_member_list_is_not_served_to_another_team()
    {
        var cache = new FakeCache();
        cache.Entries[CacheKeys.TeamMembers(TeamB)] = new List<TeamMemberDto>
        {
            new(_memberB.Id, _memberB.Email, "B", "Member", "Member")
        };
        var handler = new GetTeamMembersQueryHandler(_teams, cache, GuardFor(_memberA));

        await Assert.ThrowsAsync<NotFoundException>(() => handler.Handle(new GetTeamMembersQuery(TeamB), default));
        Assert.Equal(0, cache.Reads);
    }

    [Fact]
    public async Task Admin_can_list_any_teams_members()
    {
        var handler = new GetTeamMembersQueryHandler(_teams, new FakeCache(), GuardFor(_admin));

        var members = await handler.Handle(new GetTeamMembersQuery(TeamB), default);

        Assert.Equal(_memberB.Id, Assert.Single(members).Id);
    }
}
