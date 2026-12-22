using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.ComponentModel.DataAnnotations;
using TSQR.Common.Authorization;
using TSQR.ToolLibrary.WebApi.Controllers.Dtos;
using TSQR.ToolLibrary.WebApi.Queries;
using TSQR.ToolLibrary.WebApi.Security;

namespace TSQR.ToolLibrary.WebApi.Controllers;

/// <summary>
/// Read-side view of loans, read from the Loans table. Callers without
/// <c>loans.manage</c> see only the loans of the member linked to their token.
/// </summary>
[ApiController]
[Authorize]
[Route("api/loans")]
public sealed class LoansReadController(
    IInteractor<GetLoansQuery, PagedResult<LoanListItem>> list,
    IInteractor<GetLoanByIdQuery, LoanListItem?> byId,
    ICurrentUser currentUser,
    ICurrentMemberResolver currentMember)
    : ControllerBase
{
    [HttpGet]
    public async Task<PagedResult<LoanListItem>> List(
        [FromQuery] int? memberId,
        [FromQuery] int? toolId,
        [FromQuery][Range(1, 6)] int? status,
        [FromQuery][Range(1, int.MaxValue)] int page = 1,
        [FromQuery][Range(1, 100)] int pageSize = 20,
        CancellationToken ct = default)
    {
        var viewer = await GetViewerAsync(ct);
        return await list.ExecuteAsync(new GetLoansQuery(memberId, toolId, status, page, pageSize, viewer), ct);
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<LoanListItem>> Get(int id, CancellationToken ct = default)
    {
        var viewer = await GetViewerAsync(ct);
        var loan = await byId.ExecuteAsync(new GetLoanByIdQuery(id, viewer), ct);
        if (loan is null)
            return NotFound();
        return loan;
    }

    private async Task<LoanViewer> GetViewerAsync(CancellationToken ct) =>
        new(currentUser.HasPermission(Permissions.LoansManage), (await currentMember.GetMemberIdAsync(ct))?.Value);
}
