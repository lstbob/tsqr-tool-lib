using Dapper;
using TSQR.ToolLibrary.Domain.Aggregates.LoanAggregate;
using TSQR.ToolLibrary.Infrastructure.Persistence.Relational.Abstractions;
using TSQR.ToolLibrary.WebApi.Controllers.Dtos;

namespace TSQR.ToolLibrary.WebApi.Queries;

public sealed record LoanViewer(bool CanReadAll, int? MemberId);

public record GetLoansQuery(int? MemberId, int? ToolId, int? Status, int Page, int PageSize, LoanViewer Viewer);

public record GetLoanByIdQuery(int Id, LoanViewer Viewer);

internal static class LoanSql
{
    public const string Projection = """
        SELECT l.Id AS Id, l.Id AS LoanId, l.ItemId, i.ToolId, t.Model AS ToolModel, i.SerialNumber,
               l.MemberId, NULLIF(md.FullName, '') AS MemberName,
               l.CheckoutDate, l.DueDate, l.ReturnedDate, l.Status, l.RenewalCount, l.FineAccrued
        FROM Loans l
        JOIN InventoryItems i ON i.Id = l.ItemId AND i.CommunityId = l.CommunityId
        JOIN Tools t ON t.Id = i.ToolId
        LEFT JOIN Members m ON m.Id = l.MemberId AND m.CommunityId = l.CommunityId
        LEFT JOIN MemberDisplayNames md ON md.MemberId = m.Id
        """;

    public sealed record Row(int Id, int LoanId, int ItemId, int ToolId, string? ToolModel, string? SerialNumber,
        int MemberId, string? MemberName, DateTime CheckoutDate, DateTime DueDate, DateTime? ReturnedDate,
        int Status, int RenewalCount, decimal FineAccrued);

    public static LoanListItem ToItem(Row r) => new(
        r.Id, r.LoanId, r.ItemId, r.ToolId, r.ToolModel ?? "", r.SerialNumber ?? "", r.MemberId, r.MemberName,
        r.CheckoutDate, r.DueDate, r.ReturnedDate, r.Status, ((LoanStatus)r.Status).ToString(),
        r.RenewalCount, r.FineAccrued);
}

public sealed class GetLoansHandler(ISqlUnitOfWork uow, ICurrentCommunity currentCommunity)
    : IInteractor<GetLoansQuery, PagedResult<LoanListItem>>
{
    private const int ActiveStatus = 1;

    public async Task<PagedResult<LoanListItem>> ExecuteAsync(GetLoansQuery q, CancellationToken ct = default)
    {
        if (!q.Viewer.CanReadAll && q.Viewer.MemberId is null)
            return new PagedResult<LoanListItem>([], 0, q.Page, q.PageSize);

        var p = new DynamicParameters();
        p.Add("CommunityId", currentCommunity.CommunityId.Value);
        p.Add("Status", q.Status ?? ActiveStatus);
        var where = "WHERE l.CommunityId = @CommunityId AND l.Status = @Status";
        if (q.MemberId is > 0)
        {
            where += " AND l.MemberId = @MemberId";
            p.Add("MemberId", q.MemberId);
        }
        if (q.ToolId is > 0)
        {
            where += " AND i.ToolId = @ToolId";
            p.Add("ToolId", q.ToolId);
        }
        if (!q.Viewer.CanReadAll)
        {
            where += " AND l.MemberId = @ViewerMemberId";
            p.Add("ViewerMemberId", q.Viewer.MemberId);
        }

        var total = await uow.Connection.ExecuteScalarAsync<int>(
            $"SELECT COUNT(*) FROM Loans l JOIN InventoryItems i ON i.Id = l.ItemId AND i.CommunityId = l.CommunityId {where}", p);

        p.Add("PageSize", q.PageSize);
        p.Add("Offset", (long)(q.Page - 1) * q.PageSize);
        var rows = await uow.Connection.QueryAsync<LoanSql.Row>(
            $"{LoanSql.Projection} {where} ORDER BY l.CheckoutDate DESC, l.Id DESC LIMIT @PageSize OFFSET @Offset", p);
        return new PagedResult<LoanListItem>(rows.Select(LoanSql.ToItem).ToList(), total, q.Page, q.PageSize);
    }
}

public sealed class GetLoanByIdHandler(ISqlUnitOfWork uow, ICurrentCommunity currentCommunity)
    : IInteractor<GetLoanByIdQuery, LoanListItem?>
{
    public async Task<LoanListItem?> ExecuteAsync(GetLoanByIdQuery q, CancellationToken ct = default)
    {
        if (!q.Viewer.CanReadAll && q.Viewer.MemberId is null)
            return null;

        var p = new DynamicParameters();
        p.Add("Id", q.Id);
        p.Add("CommunityId", currentCommunity.CommunityId.Value);
        var where = "WHERE l.Id = @Id AND l.CommunityId = @CommunityId";
        if (!q.Viewer.CanReadAll)
        {
            where += " AND l.MemberId = @ViewerMemberId";
            p.Add("ViewerMemberId", q.Viewer.MemberId);
        }

        var row = await uow.Connection.QuerySingleOrDefaultAsync<LoanSql.Row>($"{LoanSql.Projection} {where}", p);
        return row is null ? null : LoanSql.ToItem(row);
    }
}
