using TSQR.ToolLibrary.Infrastructure.Persistence.Relational.Abstractions;

namespace TSQR.ToolLibrary.WebApi.Queries;

public record GetFineBalanceQuery(int MemberId);

public sealed record FineBalance(int MemberId, decimal Balance, string Currency);

public sealed class GetFineBalanceHandler(ISqlUnitOfWork uow, ICurrentCommunity currentCommunity)
    : IInteractor<GetFineBalanceQuery, FineBalance?>
{
    public async Task<FineBalance?> ExecuteAsync(GetFineBalanceQuery query, CancellationToken ct)
    {
        return await uow.Connection.QuerySingleOrDefaultAsync<FineBalance>(
            @"SELECT m.Id AS MemberId,
                     COALESCE(SUM(CASE WHEN e.Kind = 1 THEN e.Amount ELSE -e.Amount END), 0) AS Balance,
                     COALESCE(TRIM(a.Currency), @DefaultCurrency) AS Currency
              FROM Members m
              LEFT JOIN FineAccounts a ON a.MemberId = m.Id AND a.CommunityId = m.CommunityId
              LEFT JOIN FineLedgerEntries e ON e.FineAccountId = a.Id
              WHERE m.Id = @MemberId AND m.CommunityId = @CommunityId
              GROUP BY m.Id, a.Currency",
            new
            {
                query.MemberId,
                CommunityId = currentCommunity.CommunityId.Value,
                DefaultCurrency = Money.DefaultCurrency,
            });
    }
}
