using TSQR.ToolLibrary.Infrastructure.Persistence.Relational.Abstractions;
using TSQR.ToolLibrary.Infrastructure.Persistence.Relational.Dapper;

namespace TSQR.ToolLibrary.Infrastructure.Persistence.Relational.Dapper.Repositories;

public sealed class ManufacturerLookup(ISqlUnitOfWork uow, ICurrentCommunity currentCommunity) : IManufacturerLookup
{
    public async Task<List<Manufacturer>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        var rows = await uow.Connection.QueryAsync<ManufacturerRow>(
            "SELECT Id, Name, CommunityId FROM Manufacturers WHERE CommunityId = @CommunityId ORDER BY Name",
            new { CommunityId = currentCommunity.CommunityId.Value });
        return rows.Select(r => Manufacturer.Create(new ManufacturerId(r.Id), r.Name, r.CommunityId)).ToList();
    }

    public async Task<Manufacturer?> GetByIdAsync(ManufacturerId id, CancellationToken cancellationToken = default)
    {
        var row = await uow.Connection.QuerySingleOrDefaultAsync<ManufacturerRow>(
            "SELECT Id, Name, CommunityId FROM Manufacturers WHERE Id = @Id AND CommunityId = @CommunityId",
            new { Id = id.Value, CommunityId = currentCommunity.CommunityId.Value });
        return row is null ? null : Manufacturer.Create(new ManufacturerId(row.Id), row.Name, row.CommunityId);
    }

    private sealed record ManufacturerRow(int Id, string Name, int CommunityId);
}
