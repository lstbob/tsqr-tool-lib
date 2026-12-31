using TSQR.Common.DomainKernel;
using TSQR.ToolLibrary.Application.Security;
using TSQR.ToolLibrary.Domain;
using TSQR.ToolLibrary.Infrastructure.Persistence.Relational.Abstractions;

namespace TSQR.ToolLibrary.Infrastructure.UnitTests;

internal sealed class FakeCurrentCommunity(int communityId) : ICurrentCommunity
{
    public CommunityId CommunityId { get; } = CommunityId.Create(communityId).Value;
}

internal sealed class StubSqlUnitOfWork(ISqlConnection connection) : ISqlUnitOfWork
{
    public ISqlConnection Connection { get; } = connection;

    public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult(0);

    public Task RollbackAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
}

internal sealed class StubEventCollector : IDomainEventCollector
{
    private readonly List<Entity> tracked = [];

    public IReadOnlyCollection<Entity> TrackedAggregates => tracked;

    public void Track(Entity aggregate) => tracked.Add(aggregate);

    public void Clear() => tracked.Clear();
}

internal sealed class RecordingSqlConnection : ISqlConnection
{
    public List<(string Sql, object? Parameters)> Calls { get; } = [];

    public Func<string, object?, object?>? Scalar { get; init; }

    public Func<Type, object?>? Row { get; init; }

    public Task<IEnumerable<T>> QueryAsync<T>(string sql, object? parameters = null)
    {
        Calls.Add((sql, parameters));
        return Task.FromResult(Enumerable.Empty<T>());
    }

    public Task<T?> QuerySingleOrDefaultAsync<T>(string sql, object? parameters = null)
    {
        Calls.Add((sql, parameters));
        return Task.FromResult(Row?.Invoke(typeof(T)) is T row ? row : default);
    }

    public Task<T> ExecuteScalarAsync<T>(string sql, object? parameters = null)
    {
        Calls.Add((sql, parameters));
        return Task.FromResult(ConvertScalar<T>(Scalar?.Invoke(sql, parameters)));
    }

    public Task<int> ExecuteAsync(string sql, object? parameters = null)
    {
        Calls.Add((sql, parameters));
        return Task.FromResult(0);
    }

    public IEnumerable<T> Query<T>(string sql, object? parameters = null)
    {
        Calls.Add((sql, parameters));
        return [];
    }

    public T? QuerySingleOrDefault<T>(string sql, object? parameters = null)
    {
        Calls.Add((sql, parameters));
        return default;
    }

    public T ExecuteScalar<T>(string sql, object? parameters = null)
    {
        Calls.Add((sql, parameters));
        return ConvertScalar<T>(Scalar?.Invoke(sql, parameters));
    }

    public int Execute(string sql, object? parameters = null)
    {
        Calls.Add((sql, parameters));
        return 0;
    }

    public void Dispose() { }

    public static object? Parameter(object? parameters, string name) =>
        parameters?.GetType()
            .GetProperties()
            .FirstOrDefault(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase))
            ?.GetValue(parameters);

    private static T ConvertScalar<T>(object? value)
    {
        if (value is null)
            return default!;

        return (T)Convert.ChangeType(value, Nullable.GetUnderlyingType(typeof(T)) ?? typeof(T));
    }
}
