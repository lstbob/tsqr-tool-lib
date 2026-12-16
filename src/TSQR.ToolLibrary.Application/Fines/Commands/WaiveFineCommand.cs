using MemberAgg = TSQR.ToolLibrary.Domain.Aggregates.MemberAggregate.Member;

using TSQR.ToolLibrary.Application.Security;

namespace TSQR.ToolLibrary.Application.Fines.Commands;

public record WaiveFineCommand(MemberId MemberId, decimal Amount, string Reason, MemberId? RecordedBy);

public class WaiveFineCommandHandler(
    IRepository<MemberAgg, MemberId> memberRepository,
    IFineAccountRepository fineAccounts,
    DomainEventOrchestrator orchestrator)
    : IInteractor<WaiveFineCommand, Result>
{
    public async Task<Result> ExecuteAsync(WaiveFineCommand command, CancellationToken cancellationToken)
    {
        var memberResult = await memberRepository.EnsureInCommunityAsync(
            command.MemberId, nameof(command.MemberId), cancellationToken);
        if (memberResult.IsFailure)
            return memberResult.Error;

        var money = Money.Create(command.Amount, Money.DefaultCurrency);
        if (money.IsFailure)
            return money.Error;

        var account = await fineAccounts.GetByMemberAsync(command.MemberId, cancellationToken);
        if (account is null)
        {
            var reasonResult = CheckReason(command.Reason);
            if (reasonResult.IsFailure)
                return reasonResult.Error;

            return new DomainError("amount", "Waiver exceeds the outstanding balance.");
        }

        var waiveResult = account.Waive(money.Value, command.Reason, command.RecordedBy, DateTime.UtcNow);
        if (waiveResult.IsFailure)
            return waiveResult.Error;

        fineAccounts.Update(account);
        await orchestrator.SaveEntitiesAsync(account, cancellationToken);

        return Result.Success();
    }

    private static Result CheckReason(string reason)
    {
        if (string.IsNullOrWhiteSpace(reason))
            return new ValidationError("reason", "A reason is required to waive a fine.");

        if (reason.Trim().Length > 500)
            return new ValidationError("reason", "Reason must be 500 characters or fewer.");

        return Result.Success();
    }
}
