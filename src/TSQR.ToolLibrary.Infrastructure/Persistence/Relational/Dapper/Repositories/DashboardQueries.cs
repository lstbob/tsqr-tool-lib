using TSQR.ToolLibrary.Application.Queries;
using TSQR.ToolLibrary.Infrastructure.Persistence.Relational.Abstractions;

namespace TSQR.ToolLibrary.Infrastructure.Persistence.Relational.Dapper.Repositories;

public sealed class DashboardQueries(ISqlUnitOfWork uow, ICurrentCommunity currentCommunity) : IDashboardQueries
{
    public async Task<DashboardData> GetStatsAsync(CancellationToken cancellationToken = default)
    {
        var db = uow.Connection;
        var parameters = new { CommunityId = currentCommunity.CommunityId.Value };

        var totalTools = await db.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM Tools WHERE CommunityId = @CommunityId", parameters);
        var totalMembers = await db.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM Members WHERE CommunityId = @CommunityId", parameters);
        var activeLoans = await db.ExecuteScalarAsync<int>(
            "SELECT COUNT(*) FROM InventoryItems WHERE Status = 3 AND CommunityId = @CommunityId", parameters
        );
        var underMaintenance = await db.ExecuteScalarAsync<int>(
            "SELECT COUNT(*) FROM InventoryItems WHERE IsUnderRepair = TRUE AND CommunityId = @CommunityId", parameters
        );
        var pendingReservations = await db.ExecuteScalarAsync<int>(
            "SELECT COUNT(*) FROM Reservations WHERE Status = 1 AND CommunityId = @CommunityId", parameters
        );

        return new DashboardData(
            totalTools,
            totalMembers,
            activeLoans,
            underMaintenance,
            pendingReservations
        );
    }
}
