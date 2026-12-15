using TSQR.ToolLibrary.Infrastructure.Persistence.Relational.Abstractions;

namespace TSQR.ToolLibrary.Infrastructure.Persistence.Relational.Dapper.Mappings;

internal sealed record InventoryItemRow
{
    public int Id { get; init; }
    public int ToolId { get; init; }
    public int OriginalOwnerId { get; init; }
    public DateTime InitialAcquisitionDate { get; init; }
    public string SerialNumber { get; init; } = null!;
    public ItemStatus Status { get; init; }
    public Condition Condition { get; init; }
    public int? CurrentHolderId { get; init; }
    public DateTime? LastBorrowedDate { get; init; }
    public int LoanCount { get; init; }
    public long TotalUsageTimeTicks { get; init; }
    public bool IsUnderRepair { get; init; }
    public int CommunityId { get; init; }
    public long RowVersion { get; init; }
}

internal sealed record InventoryItemInsertDto(
    int ToolId,
    int OriginalOwnerId,
    DateTime InitialAcquisitionDate,
    string SerialNumber,
    ItemStatus Status,
    Condition Condition,
    int? CurrentHolderId,
    DateTime? LastBorrowedDate,
    int LoanCount,
    long TotalUsageTimeTicks,
    bool IsUnderRepair,
    int CommunityId);

internal sealed record InventoryItemUpdateDto(
    int Id,
    int ToolId,
    int OriginalOwnerId,
    DateTime InitialAcquisitionDate,
    string SerialNumber,
    ItemStatus Status,
    Condition Condition,
    int? CurrentHolderId,
    DateTime? LastBorrowedDate,
    int LoanCount,
    long TotalUsageTimeTicks,
    bool IsUnderRepair,
    int CommunityId,
    long RowVersion);

public sealed class InventoryItemMapping : ISqlEntityMapping<InventoryItem, InventoryItemId>
{
    public string TableName => "InventoryItems";

    public string InsertSql =>
        @"INSERT INTO InventoryItems (ToolId, OriginalOwnerId, InitialAcquisitionDate, SerialNumber,
                Status, Condition, CurrentHolderId, LastBorrowedDate,
                LoanCount, TotalUsageTimeTicks, IsUnderRepair, CommunityId)
          VALUES (@ToolId, @OriginalOwnerId, @InitialAcquisitionDate, @SerialNumber,
                @Status, @Condition, @CurrentHolderId, @LastBorrowedDate,
                @LoanCount, @TotalUsageTimeTicks, @IsUnderRepair, @CommunityId)
";

    public string UpdateSql =>
        @"UPDATE InventoryItems
          SET ToolId = @ToolId, OriginalOwnerId = @OriginalOwnerId,
              InitialAcquisitionDate = @InitialAcquisitionDate,
              SerialNumber = @SerialNumber, Status = @Status,
              Condition = @Condition, CurrentHolderId = @CurrentHolderId,
              LastBorrowedDate = @LastBorrowedDate,
              LoanCount = @LoanCount,
              TotalUsageTimeTicks = @TotalUsageTimeTicks,
              IsUnderRepair = @IsUnderRepair
          WHERE Id = @Id AND CommunityId = @CommunityId AND xmin::text::bigint = @RowVersion
          RETURNING xmin::text::bigint";

    public string DeleteSql =>
        "DELETE FROM InventoryItems WHERE Id = @Id AND CommunityId = @CommunityId AND xmin::text::bigint = @RowVersion";

    public async Task<InventoryItem?> GetByIdAsync(ISqlConnection db, InventoryItemId id, int communityId)
    {
        var row = await db.QuerySingleOrDefaultAsync<InventoryItemRow>(
            @"SELECT Id, ToolId, OriginalOwnerId, InitialAcquisitionDate, SerialNumber,
                     Status, Condition, CurrentHolderId, LastBorrowedDate,
                     LoanCount, TotalUsageTimeTicks, IsUnderRepair, CommunityId,
                     xmin::text::bigint AS RowVersion
              FROM InventoryItems WHERE Id = @Id AND CommunityId = @CommunityId", new { Id = id.Value, CommunityId = communityId });

        if (row is null)
            return null;

        var item = InventoryItem.Create(
            new InventoryItemId(row.Id),
            new ToolId(row.ToolId),
            new MemberId(row.OriginalOwnerId),
            row.InitialAcquisitionDate,
            row.SerialNumber,
            row.Status,
            row.Condition,
            row.CurrentHolderId is null ? null : new MemberId(row.CurrentHolderId.Value),
            row.LastBorrowedDate,
            row.LoanCount,
            TimeSpan.FromTicks(row.TotalUsageTimeTicks),
            row.CommunityId);

        item.SetRowVersion(row.RowVersion);
        return item;
    }

    public Task<long> GetRowVersionAsync(ISqlConnection db, InventoryItemId id) =>
        db.ExecuteScalarAsync<long>(
            "SELECT xmin::text::bigint FROM InventoryItems WHERE Id = @Id",
            new { Id = id.Value });

    public object ToInsertParameters(InventoryItem entity) => new InventoryItemInsertDto(
        entity.ToolId.Value,
        entity.OriginalOwnerId.Value,
        entity.InitialAcquisitionDate,
        entity.SerialNumber,
        entity.Status,
        entity.Condition,
        entity.CurrentHolderId?.Value,
        entity.LastBorrowedDate,
        entity.LoanCount,
        entity.TotalUsageTime.Ticks,
        entity.IsUnderRepair,
        entity.CommunityId);

    public object ToUpdateParameters(InventoryItem entity) => new InventoryItemUpdateDto(
        entity.Id.Value,
        entity.ToolId.Value,
        entity.OriginalOwnerId.Value,
        entity.InitialAcquisitionDate,
        entity.SerialNumber,
        entity.Status,
        entity.Condition,
        entity.CurrentHolderId?.Value,
        entity.LastBorrowedDate,
        entity.LoanCount,
        entity.TotalUsageTime.Ticks,
        entity.IsUnderRepair,
        entity.CommunityId,
        entity.RowVersion);

    public object ToDeleteParameters(InventoryItem entity) =>
        new { Id = entity.Id.Value, CommunityId = entity.CommunityId, RowVersion = entity.RowVersion };

    public InventoryItemId CreateId(object databaseId) => new(Convert.ToInt32(databaseId));
}
