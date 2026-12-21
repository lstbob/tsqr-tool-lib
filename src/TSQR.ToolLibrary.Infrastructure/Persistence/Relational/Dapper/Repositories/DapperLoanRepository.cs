using TSQR.ToolLibrary.Infrastructure.Persistence.Relational.Abstractions;
using TSQR.ToolLibrary.Infrastructure.Persistence.Relational.Dapper;
using TSQR.ToolLibrary.Infrastructure.Persistence.Relational.Dapper.Mappings;

namespace TSQR.ToolLibrary.Infrastructure.Persistence.Relational.Dapper.Repositories;

public sealed class DapperLoanRepository(
    ISqlUnitOfWork uow,
    ISqlEntityMapping<Loan, LoanId> mapping,
    ISqlDialect dialect,
    IDomainEventCollector eventCollector,
    ICurrentCommunity currentCommunity)
    : SqlRepository<Loan, LoanId>(uow, mapping, dialect, eventCollector, currentCommunity), ILoanRepository
{
    public async Task<IReadOnlyCollection<Loan>> GetActiveLoansByMemberAsync(
        MemberId memberId,
        CancellationToken cancellationToken = default)
    {
        var rows = await Database.QueryAsync<LoanRow>(
            @"SELECT Id, MemberId, CheckoutDate, DueDate, ItemId,
                     Status, ReturnedDate, FineAccrued, LateFeePerDay, RenewalCount, CommunityId, ReturnReminderSentAt,
                     xmin::text::bigint AS RowVersion
               FROM Loans
               WHERE MemberId = @MemberId AND Status = @Status AND CommunityId = @CommunityId",
            new { MemberId = memberId.Value, Status = (int)LoanStatus.Active, CommunityId = CurrentCommunity.CommunityId.Value });

        return rows.Select(ToLoan).ToList();
    }

    public async Task<Loan?> GetActiveLoanByItemAsync(
        InventoryItemId itemId,
        CancellationToken cancellationToken = default)
    {
        var rows = await Database.QueryAsync<LoanRow>(
            @"SELECT Id, MemberId, CheckoutDate, DueDate, ItemId,
                     Status, ReturnedDate, FineAccrued, LateFeePerDay, RenewalCount, CommunityId, ReturnReminderSentAt,
                     xmin::text::bigint AS RowVersion
               FROM Loans
               WHERE ItemId = @ItemId AND Status = @Status AND CommunityId = @CommunityId
               ORDER BY CheckoutDate DESC
               LIMIT 1",
            new { ItemId = itemId.Value, Status = (int)LoanStatus.Active, CommunityId = CurrentCommunity.CommunityId.Value });

        var row = rows.FirstOrDefault();
        return row is null ? null : ToLoan(row);
    }

    private static Loan ToLoan(LoanRow row)
    {
        var loan = Loan.Rehydrate(
            row.Id,
            row.MemberId,
            row.CheckoutDate,
            row.DueDate,
            row.ItemId,
            row.Status,
            row.ReturnedDate,
            row.FineAccrued,
            row.LateFeePerDay,
            row.RenewalCount,
            row.CommunityId,
            row.ReturnReminderSentAt);

        loan.SetRowVersion(row.RowVersion);
        return loan;
    }
}
