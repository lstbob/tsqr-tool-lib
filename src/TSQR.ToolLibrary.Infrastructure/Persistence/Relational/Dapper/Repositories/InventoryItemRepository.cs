using TSQR.ToolLibrary.Infrastructure.Persistence.Relational.Abstractions;
using TSQR.ToolLibrary.Infrastructure.Persistence.Relational.Dapper;

namespace TSQR.ToolLibrary.Infrastructure.Persistence.Relational.Dapper.Repositories;

internal sealed record MaintenanceRecordRow
{
    public MaintenanceRecordId Id { get; init; } = null!;
    public InventoryItemId ItemId { get; init; } = null!;
    public MemberId ReportedById { get; init; } = null!;
    public DateTime ReportedDate { get; init; }
    public string Description { get; init; } = null!;
    public MaintenanceStatus Status { get; init; }
    public MemberId? CompletedById { get; init; }
    public DateTime? CompletedDate { get; init; }
    public Condition? ResultingCondition { get; init; }
    public int CommunityId { get; init; }
    public long RowVersion { get; init; }
}

public sealed class InventoryItemRepository(
    ISqlUnitOfWork uow,
    ISqlEntityMapping<InventoryItem, InventoryItemId> itemMapping,
    ISqlEntityMapping<MaintenanceRecord, MaintenanceRecordId> recordMapping,
    ISqlDialect dialect,
    IDomainEventCollector eventCollector,
    ICurrentCommunity currentCommunity)
    : SqlRepository<InventoryItem, InventoryItemId>(uow, itemMapping, dialect, eventCollector, currentCommunity),
        IRepository<InventoryItem, InventoryItemId>
{
    private static readonly MaintenanceStatus[] OpenStatuses =
        [MaintenanceStatus.Reported, MaintenanceStatus.InProgress];

    private static readonly int[] OpenStatusValues =
        [(int)MaintenanceStatus.Reported, (int)MaintenanceStatus.InProgress];

    public override async Task<InventoryItem?> GetByIdAsync(
        InventoryItemId id,
        CancellationToken cancellationToken = default)
    {
        var item = await base.GetByIdAsync(id, cancellationToken);
        if (item is null)
            return null;

        var row = await Database.QuerySingleOrDefaultAsync<MaintenanceRecordRow>(
            @"SELECT Id, ItemId, ReportedById, ReportedDate, Description,
                     Status, CompletedById, CompletedDate, ResultingCondition, CommunityId,
                     xmin::text::bigint AS RowVersion
              FROM MaintenanceRecords
              WHERE ItemId = @ItemId AND Status = ANY(@Statuses) AND CommunityId = @CommunityId
              ORDER BY Id DESC LIMIT 1",
            new { ItemId = id.Value, Statuses = OpenStatusValues, CommunityId = item.CommunityId });

        if (row is not null)
        {
            var recordResult = MaintenanceRecord.Create(
                row.Id,
                row.ItemId,
                row.ReportedById,
                row.ReportedDate,
                row.Description,
                row.Status,
                row.CompletedById,
                row.CompletedDate,
                row.ResultingCondition,
                row.CommunityId);

            if (recordResult.IsSuccess)
            {
                recordResult.Value.SetRowVersion(row.RowVersion);
                item.RehydrateRepair(recordResult.Value);
            }
        }

        return item;
    }

    public override async Task AddAsync(
        InventoryItem entity,
        CancellationToken cancellationToken = default)
    {
        await base.AddAsync(entity, cancellationToken);

        var repair = entity.GetCurrentRepair();
        if (repair is not null)
        {
            var sql = recordMapping.InsertSql + Dialect.SelectInsertedIdSuffix;
            var databaseId = await Database.ExecuteScalarAsync<object>(
                sql,
                recordMapping.ToInsertParameters(repair));

            if (databaseId is null)
                throw new InvalidOperationException(
                    "Insert for MaintenanceRecord did not return an identifier.");

            repair.SetAssignedId(recordMapping.CreateId(databaseId));
            repair.SetRowVersion(
                await recordMapping.GetRowVersionAsync(Database, repair.Id));
        }
    }

    public override void Update(InventoryItem entity)
    {
        base.Update(entity);

        var repair = entity.GetCurrentRepair();
        if (repair is not null)
        {
            if (repair.IsTransient())
            {
                var sql = recordMapping.InsertSql + Dialect.SelectInsertedIdSuffix;
                var databaseId = Database.ExecuteScalar<object>(
                    sql,
                    recordMapping.ToInsertParameters(repair));

                if (databaseId is null)
                    throw new InvalidOperationException(
                        "Insert for MaintenanceRecord did not return an identifier.");

                repair.SetAssignedId(recordMapping.CreateId(databaseId));
                repair.SetRowVersion(
                    Database.ExecuteScalar<long>(
                        "SELECT xmin::text::bigint FROM MaintenanceRecords WHERE Id = @Id",
                        new { Id = repair.Id.Value }));
            }
            else
            {
                var newRowVersion = Database.ExecuteScalar<long>(
                    recordMapping.UpdateSql,
                    recordMapping.ToUpdateParameters(repair));

                if (newRowVersion == 0)
                {
                    throw new ConcurrencyConflictException(recordMapping.TableName);
                }

                repair.SetRowVersion(newRowVersion);
            }
        }
    }
}
