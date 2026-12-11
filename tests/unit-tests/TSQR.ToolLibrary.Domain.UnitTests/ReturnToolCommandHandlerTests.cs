using Microsoft.Extensions.Logging.Abstractions;
using TSQR.Common.Events;
using TSQR.ToolLibrary.Application;
using TSQR.ToolLibrary.Application.Errors;
using TSQR.ToolLibrary.Application.Inventory.Commands;
using TSQR.ToolLibrary.Domain.Aggregates.InventoryAggregate;
using TSQR.ToolLibrary.Domain.Aggregates.MemberAggregate;
using TSQR.ToolLibrary.Domain.Aggregates.ToolAggregate;

namespace TSQR.ToolLibrary.Domain.UnitTests;

public class ReturnToolCommandHandlerTests
{
    private static readonly MemberId HolderId = new(7);
    private static readonly MemberId OtherMemberId = new(8);
    private static readonly InventoryItemId ItemId = new(1);

    [Fact]
    public async Task A_member_cannot_return_an_item_another_member_holds()
    {
        var item = MakeLoanedItem();
        var repository = new FakeInventoryRepository(item);
        var uow = new NoopUnitOfWork();
        var handler = CreateHandler(repository, uow);

        var result = await handler.ExecuteAsync(
            new ReturnToolCommand(ItemId, Condition.Good, ActorMemberId: OtherMemberId, CanManageAny: false),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.IsType<ForbiddenError>(result.Error);
        Assert.Equal(ItemStatus.Loaned, item.Status);
        Assert.Equal(HolderId, item.CurrentHolderId);
        Assert.False(repository.UpdateCalled);
        Assert.Equal(0, uow.SaveChangesAsyncCallCount);
    }

    [Fact]
    public async Task The_holder_returns_their_own_item()
    {
        var item = MakeLoanedItem();
        var repository = new FakeInventoryRepository(item);
        var uow = new NoopUnitOfWork();
        var handler = CreateHandler(repository, uow);

        var result = await handler.ExecuteAsync(
            new ReturnToolCommand(ItemId, Condition.Good, ActorMemberId: HolderId, CanManageAny: false),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(ItemStatus.Available, item.Status);
        Assert.Null(item.CurrentHolderId);
        Assert.True(repository.UpdateCalled);
        Assert.Equal(1, uow.SaveChangesAsyncCallCount);
    }

    [Fact]
    public async Task Staff_with_loans_manage_return_an_item_another_member_holds()
    {
        var item = MakeLoanedItem();
        var repository = new FakeInventoryRepository(item);
        var uow = new NoopUnitOfWork();
        var handler = CreateHandler(repository, uow);

        var result = await handler.ExecuteAsync(
            new ReturnToolCommand(ItemId, Condition.Good, ActorMemberId: OtherMemberId, CanManageAny: true),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(ItemStatus.Available, item.Status);
        Assert.Equal(1, uow.SaveChangesAsyncCallCount);
    }

    [Fact]
    public async Task Return_without_an_actor_is_forbidden()
    {
        var item = MakeLoanedItem();
        var repository = new FakeInventoryRepository(item);
        var uow = new NoopUnitOfWork();
        var handler = CreateHandler(repository, uow);

        var result = await handler.ExecuteAsync(
            new ReturnToolCommand(ItemId, Condition.Good),
            CancellationToken.None);

        Assert.IsType<ForbiddenError>(result.Error);
        Assert.Equal(ItemStatus.Loaned, item.Status);
        Assert.Equal(0, uow.SaveChangesAsyncCallCount);
    }

    private static ReturnToolCommandHandler CreateHandler(FakeInventoryRepository repository, NoopUnitOfWork uow) =>
        new(
            repository,
            new DomainEventOrchestrator(
                uow,
                new NoopDispatcher(),
                new DomainEventCollector(),
                NullLogger<DomainEventOrchestrator>.Instance));

    private static InventoryItem MakeLoanedItem()
    {
        var item = InventoryItem.Create(
            ItemId,
            new ToolId(1),
            HolderId,
            DateTime.UtcNow.AddDays(-10),
            "SN-001",
            ItemStatus.Loaned,
            Condition.Good,
            currentHolderId: HolderId,
            lastBorrowedDate: DateTime.UtcNow.AddDays(-2));
        item.ClearDomainEvents();
        return item;
    }

    private sealed class FakeInventoryRepository(InventoryItem? item)
        : IRepository<InventoryItem, InventoryItemId>
    {
        public bool UpdateCalled { get; private set; }

        public Task<InventoryItem?> GetByIdAsync(
            InventoryItemId id, CancellationToken cancellationToken = default) =>
            Task.FromResult(item is not null && id == item.Id ? item : null);

        public Task AddAsync(InventoryItem entity, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public void Update(InventoryItem entity) => UpdateCalled = true;

        public void Delete(InventoryItem entity) { }
    }

    private sealed class NoopUnitOfWork : IUnitOfWork
    {
        public int SaveChangesAsyncCallCount { get; private set; }

        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            SaveChangesAsyncCallCount++;
            return Task.FromResult(0);
        }
    }

    private sealed class NoopDispatcher : IDomainEventDispatcher
    {
        public ValueTask DispatchAsync(
            IReadOnlyCollection<IDomainEvent> domainEvents,
            CancellationToken cancellationToken = default) => ValueTask.CompletedTask;

        public ValueTask DispatchPostCommitAsync(
            IReadOnlyCollection<IDomainEvent> domainEvents,
            CancellationToken cancellationToken = default) => ValueTask.CompletedTask;
    }
}
