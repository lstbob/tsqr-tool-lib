using TSQR.ToolLibrary.Infrastructure.Persistence.Relational.Abstractions;
using TSQR.ToolLibrary.Infrastructure.Persistence.Relational.Dapper.Mappings;

namespace TSQR.ToolLibrary.Infrastructure.Persistence.Relational.Dapper.Repositories;

public sealed class DapperFineAccountRepository(
    ISqlUnitOfWork uow,
    ISqlEntityMapping<FineAccount, FineAccountId> mapping,
    ISqlDialect dialect,
    IDomainEventCollector eventCollector,
    ICurrentCommunity currentCommunity)
    : SqlRepository<FineAccount, FineAccountId>(uow, mapping, dialect, eventCollector, currentCommunity),
        IFineAccountRepository
{
    public async Task<FineAccount?> GetByMemberAsync(
        MemberId memberId,
        CancellationToken cancellationToken = default)
    {
        var communityId = CurrentCommunity.CommunityId.Value;
        var row = await Database.QuerySingleOrDefaultAsync<FineAccountRow>(
            FineAccountMapping.SelectAccountColumns + " WHERE MemberId = @MemberId AND CommunityId = @CommunityId",
            new { MemberId = memberId.Value, CommunityId = communityId });

        return await FineAccountMapping.LoadAsync(Database, row, communityId);
    }

    public override async Task AddAsync(FineAccount entity, CancellationToken cancellationToken = default)
    {
        await base.AddAsync(entity, cancellationToken);

        foreach (var entry in entity.Entries.Where(e => e.IsNew))
        {
            var id = await Database.ExecuteScalarAsync<int>(
                FineAccountMapping.InsertEntrySql, EntryParameters(entity, entry));
            entry.SetAssignedId(new FineLedgerEntryId(id));
        }
    }

    public override void Update(FineAccount entity)
    {
        base.Update(entity);

        foreach (var entry in entity.Entries.Where(e => e.IsNew))
        {
            var id = Database.ExecuteScalar<int>(
                FineAccountMapping.InsertEntrySql, EntryParameters(entity, entry));
            entry.SetAssignedId(new FineLedgerEntryId(id));
        }
    }

    private static object EntryParameters(FineAccount account, FineLedgerEntry entry) => new
    {
        FineAccountId = account.Id.Value,
        Kind = (int)entry.Kind,
        Amount = entry.Amount.Amount,
        LoanId = entry.LoanId?.Value,
        entry.Reason,
        RecordedBy = entry.RecordedBy?.Value,
        entry.RecordedAt,
    };
}
