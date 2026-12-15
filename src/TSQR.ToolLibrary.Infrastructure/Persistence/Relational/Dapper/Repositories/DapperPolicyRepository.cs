using TSQR.ToolLibrary.Domain.Aggregates.LocationAggregate;
using TSQR.ToolLibrary.Domain.Aggregates.PolicyAggregate;
using TSQR.ToolLibrary.Domain.Aggregates.ToolAggregate;
using TSQR.ToolLibrary.Infrastructure.Persistence.Relational.Abstractions;
using TSQR.ToolLibrary.Infrastructure.Persistence.Relational.Dapper;

namespace TSQR.ToolLibrary.Infrastructure.Persistence.Relational.Dapper.Repositories;

public sealed class DapperPolicyRepository(
    ISqlUnitOfWork uow,
    ISqlEntityMapping<Policy, PolicyId> mapping,
    ISqlDialect dialect,
    IDomainEventCollector eventCollector,
    ICurrentCommunity currentCommunity)
    : SqlRepository<Policy, PolicyId>(uow, mapping, dialect, eventCollector, currentCommunity), IPolicyRepository
{
    public async Task<Policy?> GetByToolTypeAsync(
        ToolType toolType,
        LocationId? locationId,
        CancellationToken cancellationToken = default
    )
    {
        var rows = await Database.QueryAsync<PolicyRow>(
            @"SELECT Id, ToolType, LocationId, Name, Description,
                     LateFeePerDay, MaxLoanDurationDays, MaxRenewalCount,
                     MaxLoanReservationDays, xmin::text::bigint AS RowVersion
              FROM Policies
              WHERE ToolType = @ToolType
                AND (LocationId = @LocationId OR LocationId IS NULL)
              ORDER BY LocationId NULLS LAST
              LIMIT 1",
            new { ToolType = toolType, LocationId = locationId?.Value }
        );

        var row = rows.FirstOrDefault();
        if (row is null)
            return null;

        var result = Policy.Create(
            row.Id,
            row.ToolType,
            row.LocationId is null ? null : new LocationId(row.LocationId.Value),
            row.Name,
            row.Description,
            row.LateFeePerDay,
            row.MaxLoanDurationDays,
            row.MaxRenewalCount,
            row.MaxLoanReservationDays);

        if (!result.IsSuccess)
            return null;

        result.Value.SetRowVersion(row.RowVersion);
        return result.Value;
    }

    private sealed record PolicyRow(
        PolicyId Id,
        ToolType ToolType,
        int? LocationId,
        string Name,
        string Description,
        decimal LateFeePerDay,
        int MaxLoanDurationDays,
        int MaxRenewalCount,
        int MaxLoanReservationDays,
        long RowVersion);
}
