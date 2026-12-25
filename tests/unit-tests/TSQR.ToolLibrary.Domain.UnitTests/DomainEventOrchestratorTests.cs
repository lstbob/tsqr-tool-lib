using Microsoft.Extensions.Logging.Abstractions;
using TSQR.ToolLibrary.Application;
using TSQR.ToolLibrary.Domain.Aggregates.InventoryAggregate;
using TSQR.ToolLibrary.Domain.Aggregates.LoanAggregate;
using TSQR.ToolLibrary.Domain.Aggregates.MemberAggregate;
using TSQR.ToolLibrary.Domain.Aggregates.ToolAggregate;
using TSQR.ToolLibrary.Domain.Events;
using TSQR.Common.DomainKernel;
using TSQR.Common.Events;

namespace TSQR.ToolLibrary.Domain.UnitTests;

/// <summary>
/// Phase 1 tests: prove the in-transaction rollback contract of
/// <see cref="DomainEventOrchestrator"/>. The orchestrator must dispatch
/// domain events to handlers BEFORE committing the database transaction,
/// so a handler (or commit) failure leaves the database untouched and the
/// aggregates' event collections intact for inspection. This is the eShop
/// "Option A" pattern - the user's stated #1 priority: domain invariants
/// and aggregate data must be valid at all times.
/// </summary>
public class DomainEventOrchestratorTests
{
    private static (Member member, Member admin) MakeMemberAndAdmin()
    {
        var member = Member.Create(
            new MemberId(1),
            "Alice",
            "",
            "Smith",
            30,
            "1 Main St",
            "alice@example.com",
            "555-0100",
            MemberStatus.Active,
            isVerified: false,
            verifiedByAdminId: null,
            verificationDate: null
        );

        var admin = Member.Create(
            new MemberId(2),
            "Bob",
            "",
            "Admin",
            40,
            "2 Main St",
            "bob@example.com",
            "555-0200",
            MemberStatus.Active,
            isVerified: false,
            verifiedByAdminId: null,
            verificationDate: null
        );

        return (member, admin);
    }

    [Fact]
    public async Task SaveEntitiesAsync_WhenAllSucceed_DispatchesSavesAndClearsEvents()
    {
        var (aggregate, admin) = MakeMemberAndAdmin();
        Assert.True(aggregate.Verify(admin.Id).IsSuccess);
        var originalEvent = Assert.Single(aggregate.DomainEvents);

        var dispatched = new List<IDomainEvent>();
        var dispatcher = new RecordingDispatcher(dispatched);
        var uow = new RecordingUnitOfWork();
        var orchestrator = new DomainEventOrchestrator(
            uow, dispatcher, new DomainEventCollector(), NullLogger<DomainEventOrchestrator>.Instance);

        await orchestrator.SaveEntitiesAsync(aggregate, CancellationToken.None);

        // Dispatch happened BEFORE commit: the dispatcher recorded the
        // event reference, and SaveChangesAsync was called only once.
        Assert.Same(originalEvent, Assert.Single(dispatched));
        Assert.Equal(1, dispatcher.DispatchCallCount);
        Assert.Equal(1, uow.SaveChangesAsyncCallCount);
        // After success, events are cleared.
        Assert.Empty(aggregate.DomainEvents);
    }

    [Fact]
    public async Task SaveEntitiesAsync_WhenHandlerThrows_SaveChangesNotCalled_AndEventsRetained()
    {
        var (aggregate, admin) = MakeMemberAndAdmin();
        Assert.True(aggregate.Verify(admin.Id).IsSuccess);
        var originalEvent = Assert.Single(aggregate.DomainEvents);

        var dispatcher = new ThrowingDispatcher(new InvalidOperationException("handler boom"));
        var uow = new RecordingUnitOfWork();
        var orchestrator = new DomainEventOrchestrator(
            uow, dispatcher, new DomainEventCollector(), NullLogger<DomainEventOrchestrator>.Instance);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            orchestrator.SaveEntitiesAsync(aggregate, CancellationToken.None)
        );

        Assert.Equal("handler boom", ex.Message);

        // The handler threw before commit: SaveChangesAsync was never called,
        // so the underlying transaction will roll back on dispose. The event
        // is still on the aggregate so a caller can inspect or retry.
        Assert.Equal(0, uow.SaveChangesAsyncCallCount);
        Assert.Same(originalEvent, Assert.Single(aggregate.DomainEvents));
    }

    [Fact]
    public async Task SaveEntitiesAsync_WhenSaveChangesThrows_DoesNotClearEvents()
    {
        var (aggregate, admin) = MakeMemberAndAdmin();
        Assert.True(aggregate.Verify(admin.Id).IsSuccess);
        var originalEvent = Assert.Single(aggregate.DomainEvents);

        var dispatcher = new RecordingDispatcher(new List<IDomainEvent>());
        var uow = new ThrowingUnitOfWork(new InvalidOperationException("commit boom"));
        var orchestrator = new DomainEventOrchestrator(
            uow, dispatcher, new DomainEventCollector(), NullLogger<DomainEventOrchestrator>.Instance);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            orchestrator.SaveEntitiesAsync(aggregate, CancellationToken.None)
        );

        Assert.Equal("commit boom", ex.Message);

        // Dispatch happened (any side-effect SQL ran against the open
        // transaction), then commit threw - the transaction rolls back on
        // dispose, undoing every side effect. Events are NOT cleared, so
        // the caller can inspect what was attempted.
        Assert.Equal(1, dispatcher.DispatchCallCount);
        Assert.Same(originalEvent, Assert.Single(aggregate.DomainEvents));
    }

    [Fact]
    public async Task SaveEntitiesAsync_MultipleAggregates_DispatchesAllEventsAndClearsAll()
    {
        // Mirror LoanToolCommand: loan + item both raise events; orchestrator
        // dispatches both sets in one transaction and clears both.
        var item = InventoryItem.Create(
            new InventoryItemId(1),
            new ToolId(1),
            new MemberId(1),
            DateTime.UtcNow.AddDays(-1),
            "SN-001",
            ItemStatus.Available,
            Condition.New,
            currentHolderId: null,
            lastBorrowedDate: null
        );
        Assert.True(item.Loan(new MemberId(2)).IsSuccess);
        Assert.Single(item.DomainEvents);

        var loanResult = Loan.Create(new MemberId(2), item.Id, maxLoanDurationDays: 7, lateFeePerDay: 1.00m);
        Assert.True(loanResult.IsSuccess);
        var loan = loanResult.Value;

        var dispatched = new List<IDomainEvent>();
        var dispatcher = new RecordingDispatcher(dispatched);
        var uow = new RecordingUnitOfWork();
        var orchestrator = new DomainEventOrchestrator(
            uow, dispatcher, new DomainEventCollector(), NullLogger<DomainEventOrchestrator>.Instance);

        await orchestrator.SaveEntitiesAsync([loan, item], CancellationToken.None);

        Assert.Equal(1, dispatcher.DispatchCallCount);
        Assert.Equal(2, dispatched.Count);
        Assert.Empty(item.DomainEvents);
        Assert.Empty(loan.DomainEvents);
    }

    [Fact]
    public async Task SaveEntitiesAsync_DrainsEventsRaisedByHandlers()
    {
        var root = new TestEntity();
        var cascaded = new TestEntity();
        root.AddDomainEvent(new TestEvent("root"));

        var collector = new DomainEventCollector();
        collector.Track(cascaded);

        var dispatched = new List<IDomainEvent>();
        var dispatcher = new CascadingDispatcher(dispatched, () =>
        {
            if (dispatched.Count == 1)
                cascaded.AddDomainEvent(new TestEvent("cascaded"));
        });
        var uow = new RecordingUnitOfWork();
        var orchestrator = new DomainEventOrchestrator(
            uow, dispatcher, collector, NullLogger<DomainEventOrchestrator>.Instance);

        await orchestrator.SaveEntitiesAsync(root, CancellationToken.None);

        Assert.Equal(2, dispatcher.DispatchCallCount);
        Assert.Equal(2, dispatched.Count);
        Assert.Equal(1, uow.SaveChangesAsyncCallCount);
        Assert.Empty(root.DomainEvents);
        Assert.Empty(cascaded.DomainEvents);
    }

    // ---- Fakes (technology-agnostic, prove the swappability contract) ----

    private sealed class RecordingUnitOfWork : IUnitOfWork
    {
        public int SaveChangesAsyncCallCount { get; private set; }

        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            SaveChangesAsyncCallCount++;
            return Task.FromResult(0);
        }
    }

    private sealed class ThrowingUnitOfWork(Exception ex) : IUnitOfWork
    {
        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) =>
            throw ex;
    }

    private sealed class RecordingDispatcher(List<IDomainEvent> recorded) : IDomainEventDispatcher
    {
        public int DispatchCallCount { get; private set; }

        public ValueTask DispatchAsync(
            IReadOnlyCollection<IDomainEvent> domainEvents,
            CancellationToken cancellationToken = default
        )
        {
            DispatchCallCount++;
            recorded.AddRange(domainEvents);
            return ValueTask.CompletedTask;
        }

        public ValueTask DispatchPostCommitAsync(
            IReadOnlyCollection<IDomainEvent> domainEvents,
            CancellationToken cancellationToken = default
        ) => ValueTask.CompletedTask;
    }

    private sealed class ThrowingDispatcher(Exception ex) : IDomainEventDispatcher
    {
        public ValueTask DispatchAsync(
            IReadOnlyCollection<IDomainEvent> domainEvents,
            CancellationToken cancellationToken = default
        ) => throw ex;

        public ValueTask DispatchPostCommitAsync(
            IReadOnlyCollection<IDomainEvent> domainEvents,
            CancellationToken cancellationToken = default
        ) => throw ex;
    }

    private sealed class CascadingDispatcher(
        List<IDomainEvent> recorded,
        Action onDispatch) : IDomainEventDispatcher
    {
        public int DispatchCallCount { get; private set; }

        public ValueTask DispatchAsync(
            IReadOnlyCollection<IDomainEvent> domainEvents,
            CancellationToken cancellationToken = default
        )
        {
            DispatchCallCount++;
            recorded.AddRange(domainEvents);
            onDispatch();
            return ValueTask.CompletedTask;
        }

        public ValueTask DispatchPostCommitAsync(
            IReadOnlyCollection<IDomainEvent> domainEvents,
            CancellationToken cancellationToken = default
        ) => ValueTask.CompletedTask;
    }

    private sealed class TestEntity : Entity
    {
    }

    private sealed record TestEvent(string Name) : DomainEvent;
}

