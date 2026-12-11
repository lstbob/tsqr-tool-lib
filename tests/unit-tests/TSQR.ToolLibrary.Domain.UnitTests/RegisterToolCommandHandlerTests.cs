using Microsoft.Extensions.Logging.Abstractions;
using TSQR.Common.Events;
using TSQR.ToolLibrary.Application;
using TSQR.ToolLibrary.Application.Tool.Commands;
using TSQR.ToolLibrary.Domain.Aggregates.InventoryAggregate;
using TSQR.ToolLibrary.Domain.Aggregates.MemberAggregate;
using TSQR.ToolLibrary.Domain.Aggregates.ToolAggregate;
using TSQR.ToolLibrary.Domain.Events;

namespace TSQR.ToolLibrary.Domain.UnitTests;

public class RegisterToolCommandHandlerTests
{
    private static readonly MemberId OwnerId = new(7);
    private const int AssignedToolId = 42;

    [Fact]
    public async Task Register_ValidRequest_RaisesInventoryItemRequiredWithAssignedToolId()
    {
        var toolRepository = new IdAssigningToolRepository(AssignedToolId);
        var dispatcher = new RecordingDispatcher();
        var handler = CreateHandler(toolRepository, dispatcher);

        var result = await handler.ExecuteAsync(MakeCommand(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(new ToolId(AssignedToolId), result.Value);
        var required = Assert.Single(dispatcher.Dispatched.OfType<InventoryItemRequiredEvent>());
        Assert.NotEqual(new ToolId(0), required.ToolId);
        Assert.Equal(new ToolId(AssignedToolId), required.ToolId);
        Assert.Equal(OwnerId, required.OwnerId);
        Assert.Equal("SN-001", required.SerialNumber);
    }

    [Fact]
    public async Task Register_UnknownOwner_ReturnsNotFoundAndDoesNotAddTool()
    {
        var toolRepository = new IdAssigningToolRepository(AssignedToolId);
        var dispatcher = new RecordingDispatcher();
        var handler = CreateHandler(toolRepository, dispatcher, ownerExists: false);

        var result = await handler.ExecuteAsync(MakeCommand(), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(0, toolRepository.AddCallCount);
        Assert.Empty(dispatcher.Dispatched);
    }

    private static RegisterToolCommand MakeCommand() =>
        new(
            "Cordless Drill",
            "18V cordless drill",
            Manufacturer.Create(new ManufacturerId(1), "Acme", communityId: 1),
            ToolType.PowerTool,
            AmortizationRate.Low,
            OwnerId,
            "SN-001",
            Condition.Good);

    private static RegisterToolCommandHandler CreateHandler(
        IdAssigningToolRepository toolRepository,
        RecordingDispatcher dispatcher,
        bool ownerExists = true)
    {
        var orchestrator = new DomainEventOrchestrator(
            new NoopUnitOfWork(),
            dispatcher,
            new DomainEventCollector(),
            NullLogger<DomainEventOrchestrator>.Instance);

        return new RegisterToolCommandHandler(
            toolRepository,
            new FakeMemberRepository(ownerExists ? MakeOwner() : null),
            new FakeCurrentCommunity(1),
            orchestrator);
    }

    private static Member MakeOwner() =>
        Member.Create(
            OwnerId,
            "Alice",
            "",
            "Smith",
            30,
            "1 Main St",
            "alice@example.com",
            "555-0100",
            MemberStatus.Active,
            isVerified: true,
            verifiedByAdminId: new MemberId(99),
            verificationDate: DateTime.UtcNow,
            communityId: 1);

    private sealed class IdAssigningToolRepository(int assignedId)
        : IRepository<Tool, ToolId>
    {
        public int AddCallCount { get; private set; }

        public Task<Tool?> GetByIdAsync(
            ToolId id,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<Tool?>(null);

        public Task AddAsync(Tool entity, CancellationToken cancellationToken = default)
        {
            AddCallCount++;
            entity.SetAssignedId(new ToolId(assignedId));
            return Task.CompletedTask;
        }

        public void Update(Tool entity) { }

        public void Delete(Tool entity) { }
    }

    private sealed class FakeMemberRepository(Member? member)
        : IRepository<Member, MemberId>
    {
        public Task<Member?> GetByIdAsync(
            MemberId id,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(member is not null && id == member.Id ? member : null);

        public Task AddAsync(Member entity, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public void Update(Member entity) { }

        public void Delete(Member entity) { }
    }

    private sealed class NoopUnitOfWork : IUnitOfWork
    {
        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(0);
    }

    private sealed class RecordingDispatcher : IDomainEventDispatcher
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
}
