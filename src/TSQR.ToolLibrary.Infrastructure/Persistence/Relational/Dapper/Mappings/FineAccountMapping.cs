using TSQR.ToolLibrary.Infrastructure.Persistence.Relational.Abstractions;

namespace TSQR.ToolLibrary.Infrastructure.Persistence.Relational.Dapper.Mappings;

internal sealed record FineAccountRow
{
    public int Id { get; init; }
    public int MemberId { get; init; }
    public int CommunityId { get; init; }
    public string Currency { get; init; } = string.Empty;
    public long RowVersion { get; init; }
}

internal sealed record FineLedgerEntryRow
{
    public int Id { get; init; }
    public int Kind { get; init; }
    public decimal Amount { get; init; }
    public int? LoanId { get; init; }
    public string? Reason { get; init; }
    public int? RecordedBy { get; init; }
    public DateTime RecordedAt { get; init; }
}

public sealed class FineAccountMapping : ISqlEntityMapping<FineAccount, FineAccountId>
{
    internal const string SelectAccountColumns =
        "SELECT Id, MemberId, CommunityId, Currency, xmin::text::bigint AS RowVersion FROM FineAccounts";

    internal const string SelectEntriesSql =
        @"SELECT e.Id, e.Kind, e.Amount, e.LoanId, e.Reason, e.RecordedBy, e.RecordedAt
          FROM FineLedgerEntries e
          JOIN FineAccounts a ON a.Id = e.FineAccountId
          WHERE e.FineAccountId = @FineAccountId AND a.CommunityId = @CommunityId
          ORDER BY e.RecordedAt, e.Id";

    internal const string InsertEntrySql =
        @"INSERT INTO FineLedgerEntries (FineAccountId, Kind, Amount, LoanId, Reason, RecordedBy, RecordedAt)
          VALUES (@FineAccountId, @Kind, @Amount, @LoanId, @Reason, @RecordedBy, @RecordedAt)
          RETURNING Id";

    public string TableName => "FineAccounts";

    public string InsertSql =>
        "INSERT INTO FineAccounts (MemberId, CommunityId, Currency) VALUES (@MemberId, @CommunityId, @Currency)";

    public string UpdateSql =>
        @"UPDATE FineAccounts SET Currency = @Currency
          WHERE Id = @Id AND CommunityId = @CommunityId AND xmin::text::bigint = @RowVersion
          RETURNING xmin::text::bigint";

    public string DeleteSql =>
        "DELETE FROM FineAccounts WHERE Id = @Id AND CommunityId = @CommunityId AND xmin::text::bigint = @RowVersion";

    public async Task<FineAccount?> GetByIdAsync(ISqlConnection db, FineAccountId id, int communityId)
    {
        var row = await db.QuerySingleOrDefaultAsync<FineAccountRow>(
            SelectAccountColumns + " WHERE Id = @Id AND CommunityId = @CommunityId",
            new { Id = id.Value, CommunityId = communityId });

        return await LoadAsync(db, row, communityId);
    }

    internal static async Task<FineAccount?> LoadAsync(ISqlConnection db, FineAccountRow? row, int communityId)
    {
        if (row is null)
            return null;

        var currency = row.Currency.Trim();
        var entryRows = await db.QueryAsync<FineLedgerEntryRow>(
            SelectEntriesSql,
            new { FineAccountId = row.Id, CommunityId = communityId });

        var entries = entryRows.Select(e => FineLedgerEntry.Rehydrate(
            new FineLedgerEntryId(e.Id),
            (FineLedgerEntryKind)e.Kind,
            Money.Create(e.Amount, currency).Value,
            e.LoanId is null ? null : new LoanId(e.LoanId.Value),
            e.Reason,
            e.RecordedBy is null ? null : new MemberId(e.RecordedBy.Value),
            e.RecordedAt));

        var account = FineAccount.Rehydrate(
            new FineAccountId(row.Id), new MemberId(row.MemberId), row.CommunityId, currency, entries);
        account.SetRowVersion(row.RowVersion);
        return account;
    }

    public Task<long> GetRowVersionAsync(ISqlConnection db, FineAccountId id) =>
        db.ExecuteScalarAsync<long>(
            "SELECT xmin::text::bigint FROM FineAccounts WHERE Id = @Id",
            new { Id = id.Value });

    public object ToInsertParameters(FineAccount entity) =>
        new { MemberId = entity.MemberId.Value, entity.CommunityId, entity.Currency };

    public object ToUpdateParameters(FineAccount entity) =>
        new { Id = entity.Id.Value, entity.Currency, entity.CommunityId, entity.RowVersion };

    public object ToDeleteParameters(FineAccount entity) =>
        new { Id = entity.Id.Value, entity.CommunityId, entity.RowVersion };

    public FineAccountId CreateId(object databaseId) => new(Convert.ToInt32(databaseId));
}
