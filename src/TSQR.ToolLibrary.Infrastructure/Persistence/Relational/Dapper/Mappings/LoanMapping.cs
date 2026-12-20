using TSQR.ToolLibrary.Infrastructure.Persistence.Relational.Abstractions;

namespace TSQR.ToolLibrary.Infrastructure.Persistence.Relational.Dapper.Mappings;

internal sealed record LoanRow
{
    public LoanId Id { get; init; } = null!;
    public MemberId MemberId { get; init; } = null!;
    public DateTime CheckoutDate { get; init; }
    public DateTime DueDate { get; init; }
    public InventoryItemId ItemId { get; init; } = null!;
    public LoanStatus Status { get; init; }
    public DateTime? ReturnedDate { get; init; }
    public decimal FineAccrued { get; init; }
    public decimal LateFeePerDay { get; init; }
    public int RenewalCount { get; init; }
    public int CommunityId { get; init; }
    public DateTime? ReturnReminderSentAt { get; init; }
    public long RowVersion { get; init; }
}

internal sealed record LoanInsertDto(
    int MemberId,
    DateTime CheckoutDate,
    DateTime DueDate,
    int ItemId,
    LoanStatus Status,
    decimal FineAccrued,
    decimal LateFeePerDay,
    int RenewalCount,
    int CommunityId,
    DateTime? ReturnReminderSentAt);

internal sealed record LoanUpdateDto(
    int Id,
    int MemberId,
    DateTime CheckoutDate,
    DateTime DueDate,
    int ItemId,
    LoanStatus Status,
    DateTime? ReturnedDate,
    decimal FineAccrued,
    decimal LateFeePerDay,
    int RenewalCount,
    int CommunityId,
    DateTime? ReturnReminderSentAt,
    long RowVersion);

public sealed class LoanMapping : ISqlEntityMapping<Loan, LoanId>
{
    public string TableName => "Loans";

    public string InsertSql =>
        @"INSERT INTO Loans (MemberId, CheckoutDate, DueDate, ItemId, Status, FineAccrued, LateFeePerDay, RenewalCount, CommunityId, ReturnReminderSentAt)
          VALUES (@MemberId, @CheckoutDate, @DueDate, @ItemId, @Status, @FineAccrued, @LateFeePerDay, @RenewalCount, @CommunityId, @ReturnReminderSentAt)
";

    public string UpdateSql =>
        @"UPDATE Loans
          SET MemberId = @MemberId, CheckoutDate = @CheckoutDate,
              DueDate = @DueDate, ItemId = @ItemId,
              Status = @Status, ReturnedDate = @ReturnedDate,
              FineAccrued = @FineAccrued, LateFeePerDay = @LateFeePerDay,
              RenewalCount = @RenewalCount,
              ReturnReminderSentAt = @ReturnReminderSentAt
          WHERE Id = @Id AND CommunityId = @CommunityId AND xmin::text::bigint = @RowVersion
          RETURNING xmin::text::bigint";

    public string DeleteSql =>
        "DELETE FROM Loans WHERE Id = @Id AND CommunityId = @CommunityId AND xmin::text::bigint = @RowVersion";

    public async Task<Loan?> GetByIdAsync(ISqlConnection db, LoanId id, int communityId)
    {
        var row = await db.QuerySingleOrDefaultAsync<LoanRow>(
            @"SELECT Id, MemberId, CheckoutDate, DueDate, ItemId,
                     Status, ReturnedDate, FineAccrued, LateFeePerDay, RenewalCount, CommunityId, ReturnReminderSentAt,
                     xmin::text::bigint AS RowVersion
               FROM Loans WHERE Id = @Id AND CommunityId = @CommunityId", new { Id = id.Value, CommunityId = communityId });

        if (row is null)
            return null;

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

    public Task<long> GetRowVersionAsync(ISqlConnection db, LoanId id) =>
        db.ExecuteScalarAsync<long>(
            "SELECT xmin::text::bigint FROM Loans WHERE Id = @Id",
            new { Id = id.Value });

    public object ToInsertParameters(Loan entity) => new LoanInsertDto(
        entity.MemberId.Value,
        entity.CheckoutDate,
        entity.DueDate,
        entity.ItemId.Value,
        entity.Status,
        entity.FineAccrued,
        entity.LateFeePerDay,
        entity.RenewalCount,
        entity.CommunityId,
        entity.ReturnReminderSentAt);

    public object ToUpdateParameters(Loan entity) => new LoanUpdateDto(
        entity.Id.Value,
        entity.MemberId.Value,
        entity.CheckoutDate,
        entity.DueDate,
        entity.ItemId.Value,
        entity.Status,
        entity.ReturnedDate == default ? null : entity.ReturnedDate,
        entity.FineAccrued,
        entity.LateFeePerDay,
        entity.RenewalCount,
        entity.CommunityId,
        entity.ReturnReminderSentAt,
        entity.RowVersion);

    public object ToDeleteParameters(Loan entity) =>
        new { Id = entity.Id.Value, CommunityId = entity.CommunityId, RowVersion = entity.RowVersion };

    public LoanId CreateId(object databaseId) => new(Convert.ToInt32(databaseId));
}
