using Microsoft.Extensions.Logging.Abstractions;
using TSQR.Common.Errors;
using TSQR.ToolLibrary.Application;
using TSQR.ToolLibrary.Application.Inventory.Commands;
using TSQR.ToolLibrary.Application.Loan.Commands;
using TSQR.ToolLibrary.Application.Member.Commands;
using TSQR.ToolLibrary.Application.Member.Names;
using TSQR.ToolLibrary.Application.Reservation.Commands;
using TSQR.ToolLibrary.Application.Tool.Commands;
using TSQR.ToolLibrary.Domain.Aggregates.InventoryAggregate;
using TSQR.ToolLibrary.Domain.Aggregates.LoanAggregate;
using TSQR.ToolLibrary.Domain.Aggregates.MemberAggregate;
using TSQR.ToolLibrary.Domain.Aggregates.PolicyAggregate;
using TSQR.ToolLibrary.Domain.Aggregates.ReservationAggregate;
using TSQR.ToolLibrary.Domain.Aggregates.ToolAggregate;
using TSQR.ToolLibrary.Domain.Events;

namespace TSQR.ToolLibrary.Domain.UnitTests;

public sealed class TenantScopingTests
{
    private const int CommunityA = 1;
    private const int CommunityB = 2;

    private static readonly MemberId BorrowerId = new(7);
    private static readonly InventoryItemId ItemId = new(1);
    private static readonly ToolId ToolId = new(1);

    [Fact]
    public async Task A_new_aggregate_gets_the_community_of_the_caller_register_member()
    {
        var members = new StoreRepository<Member, MemberId>(m => m.CommunityId, scope: null);
        var handler = new RegisterMemberCommandHandler(
            memberRepository: members,
            currentCommunity: new FakeCurrentCommunity(CommunityB),
            orchestrator: NewOrchestrator(new CountingUnitOfWork(), new RecordingEventDispatcher()),
            memberNameWriter: new NoopMemberNameWriter());

        var result = await handler.ExecuteAsync(
            new RegisterMemberCommand(
                "Ida",
                "",
                "Tester",
                30,
                "1 Main St, Town",
                "ida@example.test",
                "555-0100",
                MemberStatus.Active),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(CommunityB, Assert.Single(members.Added).CommunityId);
    }

    [Fact]
    public async Task A_new_aggregate_gets_the_community_of_the_caller_register_tool()
    {
        var tools = new AssigningToolRepository();
        var dispatcher = new RecordingEventDispatcher();
        var handler = new RegisterToolCommandHandler(
            toolRepository: tools,
            memberRepository: new StoreRepository<Member, MemberId>(m => m.CommunityId, null, MakeMember(CommunityB)),
            currentCommunity: new FakeCurrentCommunity(CommunityB),
            orchestrator: NewOrchestrator(new CountingUnitOfWork(), dispatcher));

        var result = await handler.ExecuteAsync(
            new RegisterToolCommand(
                "Cordless Drill",
                "18V cordless drill",
                Manufacturer.Create(new ManufacturerId(1), "Acme", CommunityB),
                ToolType.PowerTool,
                AmortizationRate.Low,
                BorrowerId,
                "SN-001",
                Condition.Good),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(CommunityB, Assert.Single(tools.Added).CommunityId);
        Assert.Equal(CommunityB, Assert.Single(dispatcher.Dispatched.OfType<InventoryItemRequiredEvent>()).CommunityId);
    }

    [Fact]
    public async Task A_new_aggregate_gets_the_community_of_the_caller_reserve_tool()
    {
        var reservations = new AddedReservationRepository();
        var handler = new ReserveToolCommandHandler(
            reservationRepository: reservations,
            inventoryRepository: new StoreRepository<InventoryItem, InventoryItemId>(i => i.CommunityId, null, MakeItem(CommunityB)),
            memberRepository: new StoreRepository<Member, MemberId>(m => m.CommunityId, new FakeCurrentCommunity(CommunityB), MakeMember(CommunityB)),
            toolRepository: new ConstantToolRepository(MakeTool()),
            policyRepository: new ConstantPolicyRepository(MakePolicy()),
            currentCommunity: new FakeCurrentCommunity(CommunityB),
            orchestrator: NewOrchestrator(new CountingUnitOfWork(), new RecordingEventDispatcher()));

        var result = await handler.ExecuteAsync(
            new ReserveToolCommand(ItemId, BorrowerId, DateTime.UtcNow, ActorMemberId: BorrowerId),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(CommunityB, Assert.Single(reservations.Added).CommunityId);
    }

    [Fact]
    public async Task A_new_aggregate_gets_the_community_of_the_caller_loan_tool()
    {
        var loans = new LoanStore();
        var handler = NewLoanHandler(loans, MakeMember(CommunityB), MakeItem(CommunityB), new CountingUnitOfWork(), CommunityB);

        var result = await handler.ExecuteAsync(
            new LoanToolCommand(ItemId, BorrowerId, ActorMemberId: BorrowerId),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(CommunityB, Assert.Single(loans.Added).CommunityId);
    }

    [Fact]
    public async Task A_loan_is_rejected_when_member_and_item_belong_to_different_communities()
    {
        var loans = new LoanStore();
        var uow = new CountingUnitOfWork();
        var handler = NewLoanHandler(loans, MakeMember(CommunityA), MakeItem(CommunityB), uow, CommunityA);

        var result = await handler.ExecuteAsync(
            new LoanToolCommand(ItemId, BorrowerId, ActorMemberId: BorrowerId),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.IsType<DomainError>(result.Error);
        Assert.Empty(loans.Added);
        Assert.Equal(0, uow.SaveCount);
    }

    [Fact]
    public async Task A_command_handler_cannot_change_a_row_of_community_A_for_community_B_renew_loan()
    {
        var loan = MakeLoan(CommunityA);
        var loans = new StoreRepository<Loan, LoanId>(l => l.CommunityId, new FakeCurrentCommunity(CommunityB), loan);
        var uow = new CountingUnitOfWork();
        var handler = new RenewLoanCommandHandler(
            loans,
            new StoreRepository<InventoryItem, InventoryItemId>(i => i.CommunityId, new FakeCurrentCommunity(CommunityB)),
            new UnusedToolRepository(),
            new UnusedPolicyRepository(),
            NewOrchestrator(uow, new RecordingEventDispatcher()));

        var result = await handler.ExecuteAsync(
            new RenewLoanCommand(loan.Id, ActorMemberId: BorrowerId, CanManageAny: true),
            CancellationToken.None);

        Assert.IsType<NotFoundError>(result.Error);
        Assert.Equal(0, loan.RenewalCount);
        Assert.Equal(0, loans.UpdateCount);
        Assert.Equal(0, uow.SaveCount);
    }

    [Fact]
    public async Task A_command_handler_cannot_change_a_row_of_community_A_for_community_B_return_tool()
    {
        var item = MakeItem(CommunityA, ItemStatus.Loaned, holder: BorrowerId);
        var items = new StoreRepository<InventoryItem, InventoryItemId>(i => i.CommunityId, new FakeCurrentCommunity(CommunityB), item);
        var uow = new CountingUnitOfWork();
        var handler = new ReturnToolCommandHandler(items, NewOrchestrator(uow, new RecordingEventDispatcher()));

        var result = await handler.ExecuteAsync(
            new ReturnToolCommand(ItemId, Condition.Good, ActorMemberId: BorrowerId, CanManageAny: true),
            CancellationToken.None);

        Assert.IsType<NotFoundError>(result.Error);
        Assert.Equal(ItemStatus.Loaned, item.Status);
        Assert.Equal(BorrowerId, item.CurrentHolderId);
        Assert.Equal(0, items.UpdateCount);
        Assert.Equal(0, uow.SaveCount);
    }

    [Fact]
    public async Task A_command_handler_cannot_change_a_row_of_community_A_for_community_B_mark_tool_as_lost()
    {
        var item = MakeItem(CommunityA);
        var items = new StoreRepository<InventoryItem, InventoryItemId>(i => i.CommunityId, new FakeCurrentCommunity(CommunityB), item);
        var uow = new CountingUnitOfWork();
        var handler = new MarkToolAsLostCommandHandler(
            items,
            new StoreRepository<Member, MemberId>(m => m.CommunityId, new FakeCurrentCommunity(CommunityB)),
            NewOrchestrator(uow, new RecordingEventDispatcher()));

        var result = await handler.ExecuteAsync(
            new MarkToolAsLostCommand(ItemId, BorrowerId),
            CancellationToken.None);

        Assert.IsType<NotFoundError>(result.Error);
        Assert.Equal(ItemStatus.Available, item.Status);
        Assert.Equal(0, items.UpdateCount);
        Assert.Equal(0, uow.SaveCount);
    }

    [Fact]
    public async Task A_command_handler_cannot_change_a_row_of_community_A_for_community_B_suspend_member()
    {
        var member = MakeMember(CommunityA);
        var members = new StoreRepository<Member, MemberId>(m => m.CommunityId, new FakeCurrentCommunity(CommunityB), member);
        var uow = new CountingUnitOfWork();
        var handler = new SuspendMemberCommandHandler(members, NewOrchestrator(uow, new RecordingEventDispatcher()));

        var result = await handler.ExecuteAsync(new SuspendMemberCommand(BorrowerId), CancellationToken.None);

        Assert.IsType<NotFoundError>(result.Error);
        Assert.Equal(MemberStatus.Active, member.Status);
        Assert.Equal(0, members.UpdateCount);
        Assert.Equal(0, uow.SaveCount);
    }

    [Fact]
    public async Task A_command_handler_cannot_change_a_row_of_community_A_for_community_B_cancel_reservation()
    {
        var reservation = MakeReservation(CommunityA);
        var reservations = new StoreRepository<Reservation, ReservationId>(r => r.CommunityId, new FakeCurrentCommunity(CommunityB), reservation);
        var uow = new CountingUnitOfWork();
        var handler = new CancelReservationCommandHandler(reservations, NewOrchestrator(uow, new RecordingEventDispatcher()));

        var result = await handler.ExecuteAsync(
            new CancelReservationCommand(reservation.Id, ActorMemberId: BorrowerId, CanManageAny: true),
            CancellationToken.None);

        Assert.IsType<NotFoundError>(result.Error);
        Assert.Equal(ReservationStatus.Pending, reservation.Status);
        Assert.Equal(0, reservations.UpdateCount);
        Assert.Equal(0, uow.SaveCount);
    }

    [Fact]
    public async Task A_member_of_community_A_cannot_be_named_in_a_command_of_community_B_reserve_tool()
    {
        var reservations = new AddedReservationRepository();
        var uow = new CountingUnitOfWork();
        var handler = new ReserveToolCommandHandler(
            reservationRepository: reservations,
            inventoryRepository: new StoreRepository<InventoryItem, InventoryItemId>(i => i.CommunityId, new FakeCurrentCommunity(CommunityB), MakeItem(CommunityB)),
            memberRepository: CommunityBMembersHolding(MakeMember(CommunityA)),
            toolRepository: new ConstantToolRepository(MakeTool()),
            policyRepository: new ConstantPolicyRepository(MakePolicy()),
            currentCommunity: new FakeCurrentCommunity(CommunityB),
            orchestrator: NewOrchestrator(uow, new RecordingEventDispatcher()));

        var result = await handler.ExecuteAsync(
            new ReserveToolCommand(ItemId, BorrowerId, DateTime.UtcNow, CanReserveForOthers: true),
            CancellationToken.None);

        Assert.IsType<NotFoundError>(result.Error);
        Assert.Empty(reservations.Added);
        Assert.Equal(0, uow.SaveCount);
    }

    [Fact]
    public async Task A_member_of_community_A_cannot_be_named_in_a_command_of_community_B_mark_tool_for_repair()
    {
        var item = MakeItem(CommunityB);
        var items = new StoreRepository<InventoryItem, InventoryItemId>(i => i.CommunityId, new FakeCurrentCommunity(CommunityB), item);
        var uow = new CountingUnitOfWork();
        var handler = new MarkToolForRepairCommandHandler(
            items,
            CommunityBMembersHolding(MakeMember(CommunityA)),
            NewOrchestrator(uow, new RecordingEventDispatcher()));

        var result = await handler.ExecuteAsync(
            new MarkToolForRepairCommand(ItemId, BorrowerId, "Broken chuck"),
            CancellationToken.None);

        Assert.IsType<NotFoundError>(result.Error);
        Assert.Equal(ItemStatus.Available, item.Status);
        Assert.Equal(0, items.UpdateCount);
        Assert.Equal(0, uow.SaveCount);
    }

    [Fact]
    public async Task A_member_of_community_A_cannot_be_named_in_a_command_of_community_B_complete_repair()
    {
        var item = MakeItem(CommunityB);
        var items = new StoreRepository<InventoryItem, InventoryItemId>(i => i.CommunityId, new FakeCurrentCommunity(CommunityB), item);
        var uow = new CountingUnitOfWork();
        var handler = new CompleteRepairCommandHandler(
            items,
            CommunityBMembersHolding(MakeMember(CommunityA)),
            NewOrchestrator(uow, new RecordingEventDispatcher()));

        var result = await handler.ExecuteAsync(
            new CompleteRepairCommand(ItemId, BorrowerId, Condition.Good),
            CancellationToken.None);

        Assert.IsType<NotFoundError>(result.Error);
        Assert.Equal(0, items.UpdateCount);
        Assert.Equal(0, uow.SaveCount);
    }

    [Fact]
    public async Task A_member_of_community_A_cannot_be_named_in_a_command_of_community_B_mark_tool_as_lost()
    {
        var item = MakeItem(CommunityB);
        var items = new StoreRepository<InventoryItem, InventoryItemId>(i => i.CommunityId, new FakeCurrentCommunity(CommunityB), item);
        var uow = new CountingUnitOfWork();
        var handler = new MarkToolAsLostCommandHandler(
            items,
            CommunityBMembersHolding(MakeMember(CommunityA)),
            NewOrchestrator(uow, new RecordingEventDispatcher()));

        var result = await handler.ExecuteAsync(
            new MarkToolAsLostCommand(ItemId, BorrowerId),
            CancellationToken.None);

        Assert.IsType<NotFoundError>(result.Error);
        Assert.Equal(ItemStatus.Available, item.Status);
        Assert.Equal(0, items.UpdateCount);
        Assert.Equal(0, uow.SaveCount);
    }

    private static StoreRepository<Member, MemberId> CommunityBMembersHolding(Member member) =>
        new(m => m.CommunityId, new FakeCurrentCommunity(CommunityB), member);

    private static DomainEventOrchestrator NewOrchestrator(CountingUnitOfWork uow, RecordingEventDispatcher dispatcher) =>
        new(uow, dispatcher, new DomainEventCollector(), NullLogger<DomainEventOrchestrator>.Instance);

    private static LoanToolCommandHandler NewLoanHandler(
        LoanStore loans,
        Member member,
        InventoryItem item,
        CountingUnitOfWork uow,
        int callerCommunity) =>
        new(
            memberRepository: new StoreRepository<Member, MemberId>(m => m.CommunityId, null, member),
            loanRepository: loans,
            fineAccountRepository: new FakeFineAccountRepository(),
            inventoryRepository: new StoreRepository<InventoryItem, InventoryItemId>(i => i.CommunityId, null, item),
            toolRepository: new ConstantToolRepository(MakeTool()),
            policyRepository: new ConstantPolicyRepository(MakePolicy()),
            reservationRepository: new AddedReservationRepository(),
            currentCommunity: new FakeCurrentCommunity(callerCommunity),
            orchestrator: NewOrchestrator(uow, new RecordingEventDispatcher()));

    private static Member MakeMember(int communityId) =>
        Member.Create(
            BorrowerId,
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
            communityId: communityId);

    private static InventoryItem MakeItem(
        int communityId,
        ItemStatus status = ItemStatus.Available,
        MemberId? holder = null) =>
        InventoryItem.Create(
            ItemId,
            ToolId,
            BorrowerId,
            DateTime.UtcNow.AddDays(-10),
            "SN-001",
            status,
            Condition.Good,
            currentHolderId: holder,
            lastBorrowedDate: null,
            communityId: communityId);

    private static Loan MakeLoan(int communityId) =>
        Loan.Rehydrate(
            new LoanId(10),
            BorrowerId,
            checkoutDate: DateTime.UtcNow.AddDays(-2),
            dueDate: DateTime.UtcNow.AddDays(5),
            ItemId,
            LoanStatus.Active,
            returnedDate: null,
            fineAccrued: 0m,
            lateFeePerDay: 1m,
            renewalCount: 0,
            communityId: communityId);

    private static Reservation MakeReservation(int communityId) =>
        Reservation.Create(
            new ReservationId(5),
            ItemId,
            BorrowerId,
            DateTime.UtcNow,
            DateTime.UtcNow.AddDays(14),
            ReservationStatus.Pending,
            isConfirmed: false,
            queuePosition: 1,
            communityId: communityId);

    private static Tool MakeTool() =>
        Tool.Create(
            ToolId,
            "Cordless Drill",
            "18V cordless drill",
            Manufacturer.Create(new ManufacturerId(1), "Acme", CommunityB),
            ToolType.PowerTool,
            AmortizationRate.Low,
            communityId: CommunityB);

    private static Policy MakePolicy()
    {
        var result = Policy.Create(
            new PolicyId(1),
            ToolType.PowerTool,
            locationId: null,
            "Power tools",
            "Default power-tool policy",
            lateFeePerDay: 1m,
            maxLoanDurationDays: 7,
            maxRenewalCount: 2,
            maxLoanReservationDays: 14);
        Assert.True(result.IsSuccess);
        return result.Value;
    }

    private sealed class AssigningToolRepository : StoreRepository<Tool, ToolId>
    {
        public AssigningToolRepository()
            : base(t => t.CommunityId, scope: null)
        {
        }

        public override Task AddAsync(Tool entity, CancellationToken cancellationToken = default)
        {
            entity.SetAssignedId(new ToolId(42));
            return base.AddAsync(entity, cancellationToken);
        }
    }

    private sealed class LoanStore : StoreRepository<Loan, LoanId>, ILoanRepository
    {
        public LoanStore()
            : base(l => l.CommunityId, scope: null)
        {
        }

        public Task<IReadOnlyCollection<Loan>> GetActiveLoansByMemberAsync(
            MemberId memberId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyCollection<Loan>>(Array.Empty<Loan>());

        public Task<Loan?> GetActiveLoanByItemAsync(
            InventoryItemId itemId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<Loan?>(null);
    }

    private sealed class NoopMemberNameWriter : IMemberNameWriter
    {
        public Task SaveTypedNameAsync(MemberId memberId, string fullName, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;
    }
}
