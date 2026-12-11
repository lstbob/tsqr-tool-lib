using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.ComponentModel.DataAnnotations;
using TSQR.ToolLibrary.WebApi.Controllers.Dtos;
using TSQR.ToolLibrary.WebApi.Queries;

namespace TSQR.ToolLibrary.WebApi.Controllers;

/// <summary>
/// Read-side view of loans. A "loan" in the tool-library model is an inventory
/// item currently in <c>Loaned</c> status (ItemStatus=3); there is no separate
/// Loans table. The <c>ItemId</c> returned here corresponds to the loaned item.
/// </summary>
[ApiController]
[Authorize]
[Route("api/loans")]
public sealed class LoansReadController(
    IInteractor<GetInventoryQuery, PagedResult<InventoryListItem>> list,
    IInteractor<GetInventoryByIdQuery, InventoryListItem?> byId,
    IInteractor<GetActiveLoansByItemQuery, IReadOnlyDictionary<int, GetActiveLoansByItemHandler.Row>> activeLoans)
    : ControllerBase
{
    private const int LoanedStatus = 3;

    [HttpGet]
    public async Task<PagedResult<LoanListItem>> List(
        [FromQuery] int? memberId,
        [FromQuery] int? toolId,
        [FromQuery][Range(1, int.MaxValue)] int page = 1,
        [FromQuery][Range(1, 100)] int pageSize = 20)
    {
        // MemberId filter would require a WHERE on CurrentHolderId, which the
        // underlying inventory query doesn't expose today; expose that filtering
        // via the client by post-filtering until a dedicated loan query lands.
        var items = await list.ExecuteAsync(new GetInventoryQuery(toolId, LoanedStatus, page, pageSize));
        var rows = items.Items;
        var total = items.TotalCount;
        if (memberId is > 0 && rows.Count > 0)
        {
            rows = rows.Where(i => i.CurrentHolderId == memberId).ToList();
            total = rows.Count;
        }

        var loans = await activeLoans.ExecuteAsync(new GetActiveLoansByItemQuery(rows.Select(i => i.Id).ToList()));
        var result = rows
            .Select(i => loans.TryGetValue(i.Id, out var loan)
                ? LoanListItem.From(i, loan.LoanId, loan.DueDate)
                : LoanListItem.From(i, null, null))
            .ToList();
        return new PagedResult<LoanListItem>(result, total, page, pageSize);
    }

    [HttpGet("{id}")]
    public async Task<ActionResult<InventoryListItem>> Get(int id)
    {
        var item = await byId.ExecuteAsync(new GetInventoryByIdQuery(id));
        if (item is null || item.Status != LoanedStatus)
            return NotFound();
        return item;
    }
}