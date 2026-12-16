using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TSQR.Common.Authorization;
using TSQR.ToolLibrary.Application.Fines.Commands;
using TSQR.ToolLibrary.Application.Security;
using TSQR.ToolLibrary.WebApi.Controllers.Dtos;
using TSQR.ToolLibrary.WebApi.Queries;
using TSQR.ToolLibrary.WebApi.Security;

namespace TSQR.ToolLibrary.WebApi.Controllers;

[ApiController]
[Authorize]
[Route("api/members/{memberId:int}/fines")]
public sealed class FinesController(
    IInteractor<PayFineCommand, Result> payFine,
    IInteractor<WaiveFineCommand, Result> waiveFine,
    IInteractor<GetFineBalanceQuery, FineBalance?> getBalance,
    ICurrentUser currentUser,
    ICurrentMemberResolver currentMember
) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(FineBalance), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<ActionResult> Get(int memberId, CancellationToken ct)
    {
        var guard = AccessGuard.EnsureActingFor(
            new MemberId(memberId),
            await currentMember.GetMemberIdAsync(ct),
            currentUser.HasPermission(Permissions.LoansManage),
            "read fines");
        if (guard.IsFailure)
            return ToErrorResult(guard.Error);

        var balance = await getBalance.ExecuteAsync(new GetFineBalanceQuery(memberId), ct);
        if (balance is null)
            return NotFound(new ErrorResponse("MemberId", "Member not found."));

        return Ok(balance);
    }

    [HttpPost("pay")]
    [Authorize(Policy = Permissions.LoansManage)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<ActionResult> Pay(int memberId, PayFineRequest request, CancellationToken ct)
    {
        var result = await payFine.ExecuteAsync(
            new PayFineCommand(new MemberId(memberId), request.Amount, await currentMember.GetMemberIdAsync(ct)),
            ct);

        return result.IsSuccess ? Ok() : ToErrorResult(result.Error);
    }

    [HttpPost("waive")]
    [Authorize(Policy = Permissions.LoansManage)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<ActionResult> Waive(int memberId, WaiveFineRequest request, CancellationToken ct)
    {
        var result = await waiveFine.ExecuteAsync(
            new WaiveFineCommand(
                new MemberId(memberId),
                request.Amount,
                request.Reason ?? string.Empty,
                await currentMember.GetMemberIdAsync(ct)),
            ct);

        return result.IsSuccess ? Ok() : ToErrorResult(result.Error);
    }

    private ActionResult ToErrorResult(Error error)
    {
        return error switch
        {
            NotFoundError err => NotFound(new ErrorResponse(err.Code, err.Message)),
            ForbiddenError err => StatusCode(
                StatusCodes.Status403Forbidden,
                new ErrorResponse(err.Code, err.Message)),
            _ => BadRequest(new ErrorResponse(error.Code, error.Message)),
        };
    }
}
