using MemberAgg = TSQR.ToolLibrary.Domain.Aggregates.MemberAggregate.Member;
using LoanAgg = TSQR.ToolLibrary.Domain.Aggregates.LoanAggregate.Loan;
using ToolAgg = TSQR.ToolLibrary.Domain.Aggregates.ToolAggregate.Tool;
using PolicyAgg = TSQR.ToolLibrary.Domain.Aggregates.PolicyAggregate.Policy;

using TSQR.ToolLibrary.Domain.Services;

namespace TSQR.ToolLibrary.Application.Loan.Commands;

public record LoanToolCommand(
    InventoryItemId ItemId,
    MemberId MemberId,
    MemberId? ActorMemberId = null,
    bool CanLoanForOthers = false);

public class LoanToolCommandHandler(
    IRepository<MemberAgg, MemberId> memberRepository,
    ILoanRepository loanRepository,
    IFineAccountRepository fineAccountRepository,
    IRepository<InventoryItem, InventoryItemId> inventoryRepository,
    IToolRepository toolRepository,
    IPolicyRepository policyRepository,
    IReservationRepository reservationRepository,
    ICurrentCommunity currentCommunity,
    DomainEventOrchestrator orchestrator)
    : IInteractor<LoanToolCommand, Result<LoanId>>
{
    public async Task<Result<LoanId>> ExecuteAsync(LoanToolCommand command, CancellationToken cancellationToken)
    {
        var accessResult = AccessGuard.EnsureActingFor(
            command.MemberId,
            command.ActorMemberId,
            command.CanLoanForOthers,
            "loan a tool");
        if (accessResult.IsFailure)
            return accessResult.Error;

        var member = await memberRepository.GetByIdAsync(command.MemberId, cancellationToken);
        if (member is null)
            return new NotFoundError(nameof(command.MemberId), "Member not found.");

        var activeLoans = await loanRepository.GetActiveLoansByMemberAsync(
            command.MemberId,
            cancellationToken);
        var fineAccount = await fineAccountRepository.GetByMemberAsync(command.MemberId, cancellationToken);
        var outstandingFineBalance = fineAccount?.Balance.Amount ?? 0m;
        var activeOverdueLoanCount = activeLoans.Count(
            loan => loan.Status == LoanStatus.Active && loan.DueDate < DateTime.UtcNow);

        var eligibilityResult = member.EnsureEligibleToBorrow(
            outstandingFineBalance,
            activeOverdueLoanCount);
        if (eligibilityResult.IsFailure)
            return eligibilityResult.Error;

        if (activeLoans.Any(loan => loan.Status == LoanStatus.Active && loan.ItemId == command.ItemId))
            return new DomainError(
                nameof(command.ItemId),
                "Member already has an active loan for this tool.");

        var item = await inventoryRepository.GetByIdAsync(command.ItemId, cancellationToken);
        if (item is null)
            return new NotFoundError(nameof(command.ItemId), "Inventory item not found.");

        var communityResult = EnsureSameCommunity(member, item, command.ItemId);
        if (communityResult.IsFailure)
            return communityResult.Error;

        var reservations = await reservationRepository.GetByItemIdAsync(command.ItemId, cancellationToken);
        var queueService = new ReservationQueueService();
        var openQueue = queueService.GetOpenQueue(reservations);
        var heldReservation = openQueue.FirstOrDefault(r => r.Status is ReservationStatus.Confirmed or ReservationStatus.Active);
        if (heldReservation is not null && heldReservation.MemberId != command.MemberId)
            return new DomainError(nameof(command.ItemId), "Tool is reserved by another member.");

        var ownReservation = openQueue.FirstOrDefault(r => r.MemberId == command.MemberId);
        if (ownReservation is not null)
        {
            var queueResult = queueService.EnsureNextInLine(ownReservation, reservations);
            if (queueResult.IsFailure)
                return queueResult.Error;
        }

        var itemLoanabilityResult = EnsureItemCanBeLoaned(item);
        if (itemLoanabilityResult.IsFailure)
            return itemLoanabilityResult.Error;

        // Load the Tool so we can resolve the active Policy by ToolType. The
        // (ToolType, null) lookup returns the global policy for the tool type;
        // per-location policies are an additive follow-up. If no policy is
        // configured, the handler rejects the loan: lending without a policy
        // would silently fall back to defaults and re-introduce the orphaned-
        // policy pattern this command was refactored to close (issue #35).
        var tool = await toolRepository.GetByIdAsync(item.ToolId, cancellationToken);
        if (tool is null)
            return new NotFoundError(nameof(item.ToolId), "Tool referenced by inventory item not found.");

        var policy = await policyRepository.GetByToolTypeAsync(tool.Type, locationId: null, cancellationToken);
        if (policy is null)
            return new DomainError(nameof(PolicyAgg), "No lending policy configured for this tool type.");

        // Policy-driven factory: snapshots MaxLoanDurationDays as the new
        // DueDate, and LateFeePerDay on the Loan so the rate captured at
        // checkout is the one applied at return time. Policy changes after
        // checkout cannot retroactively affect in-flight loans.
        var loanResult = LoanAgg.Create(
            command.MemberId,
            command.ItemId,
            policy.MaxLoanDurationDays,
            policy.LateFeePerDay,
            currentCommunity.CommunityId.Value);
        if (loanResult.IsFailure)
            return loanResult.Error;

        var loan = loanResult.Value;
        await loanRepository.AddAsync(loan, cancellationToken);
        await orchestrator.SaveEntitiesAsync(loan, cancellationToken);

        return loan.Id;
    }

    private static Result EnsureSameCommunity(MemberAgg member, InventoryItem item, InventoryItemId itemId) =>
        member.CommunityId == item.CommunityId
            ? Result.Success()
            : new DomainError(nameof(itemId), "Member and inventory item belong to different communities.");

    private static Result EnsureItemCanBeLoaned(InventoryItem item)
    {
        if (item.IsUnderRepair || item.Status == ItemStatus.UnderMaintenance)
            return new DomainError(nameof(item.Status), "Tool is under repair and cannot be borrowed.");

        if (item.Status == ItemStatus.Loaned)
            return new DomainError(nameof(item.Status), "Tool is already loaned out.");

        if (item.Status == ItemStatus.Lost)
            return new DomainError(nameof(item.Status), "Tool is lost and cannot be borrowed.");

        if (item.Status is not (ItemStatus.Available or ItemStatus.Reserved))
            return new DomainError(nameof(item.Status), "Tool is not available for loan.");

        return Result.Success();
    }
}
