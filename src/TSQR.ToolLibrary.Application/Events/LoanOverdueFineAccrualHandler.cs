namespace TSQR.ToolLibrary.Application.Events;

public class LoanOverdueFineAccrualHandler(IFineAccountRepository fineAccounts)
    : IDomainEventHandler<LoanOverdueDomainEvent>
{
    ValueTask IDomainEventHandler<LoanOverdueDomainEvent>.HandleAsync(
        LoanOverdueDomainEvent domainEvent,
        CancellationToken cancellationToken) =>
        new(HandleAsync(domainEvent, cancellationToken));

    public async Task HandleAsync(LoanOverdueDomainEvent domainEvent, CancellationToken cancellationToken)
    {
        if (domainEvent.FineAccrued <= 0)
            return;

        var amount = Money.Create(domainEvent.FineAccrued, Money.DefaultCurrency);
        if (amount.IsFailure)
            throw new InvalidOperationException($"Invalid fine of loan {domainEvent.LoanId.Value}: {amount.Error.Message}");

        var account = await fineAccounts.GetByMemberAsync(domainEvent.MemberId, cancellationToken);
        var isNew = account is null;
        if (account is null)
        {
            var created = FineAccount.Create(domainEvent.MemberId, domainEvent.CommunityId, Money.DefaultCurrency);
            if (created.IsFailure)
                throw new InvalidOperationException($"Failed to open a fine account: {created.Error.Message}");

            account = created.Value;
        }

        var accrued = account.Accrue(domainEvent.LoanId, amount.Value, domainEvent.OccurredOn);
        if (accrued.IsFailure)
            throw new InvalidOperationException(
                $"Failed to accrue the fine of loan {domainEvent.LoanId.Value}: {accrued.Error.Message}");

        if (isNew)
            await fineAccounts.AddAsync(account, cancellationToken);
        else
            fineAccounts.Update(account);
    }
}
