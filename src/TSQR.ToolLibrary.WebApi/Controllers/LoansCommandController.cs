using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TSQR.Common.Authorization;
using TSQR.ToolLibrary.Application.Loan.Commands;
using TSQR.ToolLibrary.WebApi.Controllers.Dtos;
using TSQR.ToolLibrary.WebApi.Security;

namespace TSQR.ToolLibrary.WebApi.Controllers;

[ApiController]
[Authorize] // state-changing loan operations require an authenticated caller
[Route("api/loans")]
public sealed class LoansCommandController(
    IInteractor<MarkLoanAsNotReturnedCommand, Result> markNotReturned,
    IInteractor<RenewLoanCommand, Result> renewLoan,
    ICurrentUser currentUser,
    ICurrentMemberResolver currentMember
) : ControllerBase
{
    [HttpPost("{id:int}/renew")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<ActionResult> Renew(int id, CancellationToken ct)
    {
        var result = await renewLoan.ExecuteAsync(
            new RenewLoanCommand(
                new LoanId(id),
                await currentMember.GetMemberIdAsync(ct),
                currentUser.HasPermission(Permissions.LoansManage)),
            ct);
        if (result.IsSuccess)
            return Ok();

        return ToErrorResult(result.Error);
    }

    [HttpPost("mark-not-returned")]
    [Authorize(Policy = Permissions.LoansManage)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<ActionResult> MarkNotReturned(
        MarkLoanAsNotReturnedRequest request,
        CancellationToken ct
    )
    {
        var command = new MarkLoanAsNotReturnedCommand(new LoanId(request.LoanId));

        var result = await markNotReturned.ExecuteAsync(command, ct);
        if (result.IsSuccess)
            return Ok();

        return ToErrorResult(result.Error);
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
