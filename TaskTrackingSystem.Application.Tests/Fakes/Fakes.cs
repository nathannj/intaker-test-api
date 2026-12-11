using TaskTrackingSystem.Application.Common.Interfaces;
using TaskTrackingSystem.Domain.Common;
using TaskTrackingSystem.Domain.Entities;
using TaskTrackingSystem.Domain.Repositories;

namespace TaskTrackingSystem.Application.Tests.Fakes;

/// <summary>Current user backed by in-memory state; GetTeamIdAsync reads the user store like the real service does.</summary>
public class FakeCurrentUser : ICurrentUserService
{
    private readonly FakeUserRepository _users;

    public FakeCurrentUser(FakeUserRepository users, User user)
    {
        _users = users;
        UserId = user.Id;
        IsAdmin = user.Role == Domain.Enums.TeamRole.Admin;
    }

    public Guid UserId { get; }
    public bool IsAdmin { get; }

    public async Task<Guid?> GetTeamIdAsync(CancellationToken cancellationToken = default)
        => (await _users.GetByIdAsync(UserId, cancellationToken))?.TeamId;
}

public class InMemoryRepository<T> : IRepository<T> where T : BaseEntity
{
    public List<T> Items { get; } = new();

    public Task<T?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
        => Task.FromResult(Items.FirstOrDefault(i => i.Id == id));

    public Task<IReadOnlyList<T>> GetAllAsync(CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<T>>(Items.ToList());

    public Task AddAsync(T entity, CancellationToken cancellationToken = default)
    {
        Items.Add(entity);
        return Task.CompletedTask;
    }

    public void Update(T entity) { }

    public void Remove(T entity) => Items.Remove(entity);
}

public class FakeUserRepository : InMemoryRepository<User>, IUserRepository
{
    public Task<User?> GetByEmailAsync(string email, CancellationToken cancellationToken = default)
        => Task.FromResult(Items.FirstOrDefault(u => u.Email == email));

    public Task<bool> ExistsByEmailAsync(string email, CancellationToken cancellationToken = default)
        => Task.FromResult(Items.Any(u => u.Email == email));
}

public class FakeSprintRepository : InMemoryRepository<Sprint>, ISprintRepository
{
    public Task<IReadOnlyList<Sprint>> GetByTeamIdAsync(Guid teamId, CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<Sprint>>(Items.Where(s => s.TeamId == teamId).ToList());

    public Task<Sprint?> GetWithTasksAsync(Guid sprintId, CancellationToken cancellationToken = default)
        => GetByIdAsync(sprintId, cancellationToken);
}

public class FakeSprintTaskRepository : InMemoryRepository<SprintTask>, ISprintTaskRepository
{
    public Task<IReadOnlyList<SprintTask>> GetBySprintIdAsync(Guid sprintId, CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<SprintTask>>(Items.Where(t => t.SprintId == sprintId).ToList());
}

public class FakeTeamRepository : InMemoryRepository<Team>, ITeamRepository
{
    public Task<Team?> GetWithMembersAsync(Guid teamId, CancellationToken cancellationToken = default)
        => GetByIdAsync(teamId, cancellationToken);
}

public class FakeUnitOfWork : IUnitOfWork
{
    public int SaveCount { get; private set; }

    public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        SaveCount++;
        return Task.FromResult(1);
    }
}

public class FakeCache : ICacheService
{
    public Dictionary<string, object?> Entries { get; } = new();
    public int Reads { get; private set; }

    public Task<T?> GetAsync<T>(string key, CancellationToken cancellationToken = default)
    {
        Reads++;
        return Task.FromResult(Entries.TryGetValue(key, out var value) ? (T?)value : default);
    }

    public Task SetAsync<T>(string key, T value, TimeSpan? expiration = null, CancellationToken cancellationToken = default)
    {
        Entries[key] = value;
        return Task.CompletedTask;
    }

    public Task RemoveAsync(string key, CancellationToken cancellationToken = default)
    {
        Entries.Remove(key);
        return Task.CompletedTask;
    }
}
