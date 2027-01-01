using TSQR.Common.DomainKernel;
using TSQR.Common.Events;
using TSQR.ToolLibrary.Application.Security;
using TSQR.ToolLibrary.Domain.Aggregates.InventoryAggregate;
using TSQR.ToolLibrary.Domain.Aggregates.LocationAggregate;
using TSQR.ToolLibrary.Domain.Aggregates.PolicyAggregate;
using TSQR.ToolLibrary.Domain.Aggregates.ReservationAggregate;
using TSQR.ToolLibrary.Domain.Aggregates.ToolAggregate;

namespace TSQR.ToolLibrary.Domain.UnitTests;

internal sealed class FakeCurrentCommunity(int communityId) : ICurrentCommunity
{
    public CommunityId CommunityId { get; } = CommunityId.Create(communityId).Value;
}

internal sealed class CountingUnitOfWork : IUnitOfWork
{
    public int SaveCount { get; private set; }

    public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        SaveCount++;
        return Task.FromResult(0);
    }
}

internal sealed class RecordingEventDispatcher : IDomainEventDispatcher
{
    public List<IDomainEvent> Dispatched { get; } = [];

    public ValueTask DispatchAsync(
        IReadOnlyCollection<IDomainEvent> domainEvents,
        CancellationToken cancellationToken = default)
    {
        Dispatched.AddRange(domainEvents);
        return ValueTask.CompletedTask;
    }

    public ValueTask DispatchPostCommitAsync(
        IReadOnlyCollection<IDomainEvent> domainEvents,
        CancellationToken cancellationToken = default) => ValueTask.CompletedTask;
}

internal class StoreRepository<TAgg, TId> : IRepository<TAgg, TId>
    where TAgg : Entity<TId>, IAggregateRoot
    where TId : ValueObject
{
    private readonly List<TAgg> stored;
    private readonly Func<TAgg, int> communityOf;
    private readonly ICurrentCommunity? scope;

    public StoreRepository(Func<TAgg, int> communityOf, ICurrentCommunity? scope, params TAgg[] stored)
    {
        this.communityOf = communityOf;
        this.scope = scope;
        this.stored = [.. stored];
    }

    public List<TAgg> Added { get; } = [];

    public int UpdateCount { get; private set; }

    public Task<TAgg?> GetByIdAsync(TId id, CancellationToken cancellationToken = default)
    {
        var match = stored.FirstOrDefault(a => Equals(a.Id, id));
        if (match is not null && scope is not null && communityOf(match) != scope.CommunityId.Value)
            match = null;

        return Task.FromResult(match);
    }

    public virtual Task AddAsync(TAgg entity, CancellationToken cancellationToken = default)
    {
        Added.Add(entity);
        return Task.CompletedTask;
    }

    public void Update(TAgg entity) => UpdateCount++;

    public void Delete(TAgg entity) { }
}

internal sealed class UnusedToolRepository : IToolRepository
{
    public Task<Tool?> GetByIdAsync(ToolId id, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    public Task AddAsync(Tool entity, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    public void Update(Tool entity) => throw new NotSupportedException();

    public void Delete(Tool entity) => throw new NotSupportedException();
}

internal sealed class UnusedPolicyRepository : IPolicyRepository
{
    public Task<Policy?> GetByIdAsync(PolicyId id, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    public Task<Policy?> GetByToolTypeAsync(
        ToolType toolType,
        LocationId? locationId,
        CancellationToken cancellationToken = default) => throw new NotSupportedException();

    public Task AddAsync(Policy entity, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    public void Update(Policy entity) => throw new NotSupportedException();

    public void Delete(Policy entity) => throw new NotSupportedException();
}

internal sealed class AddedReservationRepository : StoreRepository<Reservation, ReservationId>, IReservationRepository
{
    public AddedReservationRepository()
        : base(r => r.CommunityId, scope: null)
    {
    }

    public override Task AddAsync(Reservation entity, CancellationToken cancellationToken = default)
    {
        entity.SetAssignedId(new ReservationId(Added.Count + 1));
        return base.AddAsync(entity, cancellationToken);
    }

    public Task<IReadOnlyCollection<Reservation>> GetByItemIdAsync(
        InventoryItemId itemId,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyCollection<Reservation>>(Array.Empty<Reservation>());
}

internal sealed class ConstantToolRepository(Tool tool) : IToolRepository
{
    public Task<Tool?> GetByIdAsync(ToolId id, CancellationToken cancellationToken = default) =>
        Task.FromResult<Tool?>(id == tool.Id ? tool : null);

    public Task AddAsync(Tool entity, CancellationToken cancellationToken = default) =>
        Task.CompletedTask;

    public void Update(Tool entity) { }

    public void Delete(Tool entity) { }
}

internal sealed class ConstantPolicyRepository(Policy policy) : IPolicyRepository
{
    public Task<Policy?> GetByIdAsync(PolicyId id, CancellationToken cancellationToken = default) =>
        Task.FromResult<Policy?>(null);

    public Task<Policy?> GetByToolTypeAsync(
        ToolType toolType,
        LocationId? locationId,
        CancellationToken cancellationToken = default) => Task.FromResult<Policy?>(policy);

    public Task AddAsync(Policy entity, CancellationToken cancellationToken = default) =>
        Task.CompletedTask;

    public void Update(Policy entity) { }

    public void Delete(Policy entity) { }
}
