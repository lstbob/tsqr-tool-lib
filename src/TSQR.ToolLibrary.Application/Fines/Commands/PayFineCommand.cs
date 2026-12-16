using MemberAgg = TSQR.ToolLibrary.Domain.Aggregates.MemberAggregate.Member;

using TSQR.ToolLibrary.Application.Security;

namespace TSQR.ToolLibrary.Application.Fines.Commands;

public record PayFineCommand(MemberId MemberId, decimal Amount, MemberId? RecordedBy);

public class PayFineCommandHandler(
    IRepository<MemberAgg, MemberId> memberRepository,
    IFineAccountRepository fineAccounts,
    DomainEventOrchestrator orchestrator)
    : IInteractor<PayFineCommand, Result>
{
    public async Task<Result> ExecuteAsync(PayFineCommand command, CancellationToken cancellationToken)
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
            return new DomainError("amount", "Payment exceeds the outstanding balance.");

        var payResult = account.Pay(money.Value, command.RecordedBy, DateTime.UtcNow);
        if (payResult.IsFailure)
            return payResult.Error;

        fineAccounts.Update(account);
        await orchestrator.SaveEntitiesAsync(account, cancellationToken);

        return Result.Success();
    }
}
