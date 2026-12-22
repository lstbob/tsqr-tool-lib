using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TSQR.Common.Authorization;
using TSQR.ToolLibrary.Application.Inventory.Commands;
using TSQR.ToolLibrary.Application.Loan.Commands;
using TSQR.ToolLibrary.Application.Tool.Commands;
using TSQR.ToolLibrary.WebApi.Controllers.Dtos;
using TSQR.ToolLibrary.WebApi.Security;

namespace TSQR.ToolLibrary.WebApi.Controllers;

[ApiController]
[Authorize] // state-changing tool operations require an authenticated caller
[Route("api/tools")]
public sealed class ToolsCommandController(
    IManufacturerLookup manufacturerLookup,
    IInteractor<RegisterToolCommand, Result<ToolId>> registerTool,
    IInteractor<UpdateToolDetailsCommand, Result> updateToolDetails,
    IInteractor<SetScarcityLevelCommand, Result> setScarcity,
    IInteractor<RemoveScarcityLevelCommand, Result> removeScarcity,
    IInteractor<LoanToolCommand, Result<LoanId>> loanTool,
    IInteractor<ReturnToolCommand, Result> returnTool,
    IInteractor<MarkToolForRepairCommand, Result> markForRepair,
    IInteractor<CompleteRepairCommand, Result> completeRepair,
    IInteractor<MarkToolAsLostCommand, Result> markAsLost,
    ICurrentUser currentUser,
    ICurrentMemberResolver currentMember
) : ControllerBase
{
    private readonly IManufacturerLookup _manufacturerLookup = manufacturerLookup;
    private readonly IInteractor<RegisterToolCommand, Result<ToolId>> _registerTool = registerTool;
    private readonly IInteractor<UpdateToolDetailsCommand, Result> _updateToolDetails =
        updateToolDetails;
    private readonly IInteractor<SetScarcityLevelCommand, Result> _setScarcity = setScarcity;
    private readonly IInteractor<RemoveScarcityLevelCommand, Result> _removeScarcity =
        removeScarcity;
    private readonly IInteractor<LoanToolCommand, Result<LoanId>> _loanTool = loanTool;
    private readonly IInteractor<ReturnToolCommand, Result> _returnTool = returnTool;
    private readonly IInteractor<MarkToolForRepairCommand, Result> _markForRepair = markForRepair;
    private readonly IInteractor<CompleteRepairCommand, Result> _completeRepair = completeRepair;
    private readonly IInteractor<MarkToolAsLostCommand, Result> _markAsLost = markAsLost;
    private readonly ICurrentUser _currentUser = currentUser;
    private readonly ICurrentMemberResolver _currentMember = currentMember;

    [HttpPost("register")]
    [Authorize(Policy = Permissions.ToolsManage)]
    [ProducesResponseType(typeof(ToolId), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ToolId>> Register(
        RegisterToolRequest request,
        CancellationToken ct
    )
    {
        var owner = await _currentMember.GetMemberIdAsync(ct);
        if (owner is null)
            return ForbiddenUnlinked();

        var manufacturer = await _manufacturerLookup.GetByIdAsync(
            new ManufacturerId(request.ManufacturerId),
            ct
        );
        if (manufacturer is null)
            return NotFound(new ErrorResponse("ManufacturerNotFound", "Manufacturer not found."));

        var command = new RegisterToolCommand(
            request.Model,
            request.Description,
            manufacturer,
            (ToolType)request.ToolType,
            (AmortizationRate)request.AmortizationRate,
            owner,
            request.SerialNumber,
            (Condition)request.InitialCondition,
            request.Metadata
        );

        var result = await _registerTool.ExecuteAsync(command, ct);
        if (result.IsSuccess)
            return Ok(result.Value);

        return ToErrorResult(result.Error);
    }

    [HttpPost("update-details")]
    [Authorize(Policy = Permissions.ToolsManage)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<ActionResult> UpdateDetails(
        UpdateToolDetailsRequest request,
        CancellationToken ct
    )
    {
        var manufacturer = await _manufacturerLookup.GetByIdAsync(
            new ManufacturerId(request.ManufacturerId),
            ct
        );
        if (manufacturer is null)
            return NotFound(new ErrorResponse("ManufacturerNotFound", "Manufacturer not found."));

        var command = new UpdateToolDetailsCommand(
            new ToolId(request.ToolId),
            request.Model,
            request.Description,
            manufacturer,
            (ToolType)request.ToolType,
            (AmortizationRate)request.AmortizationRate,
            request.Metadata
        );

        var result = await _updateToolDetails.ExecuteAsync(command, ct);
        if (result.IsSuccess)
            return Ok();

        return ToErrorResult(result.Error);
    }

    [HttpPost("scarcity")]
    [Authorize(Policy = Permissions.ToolsManage)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<ActionResult> SetScarcity(
        SetScarcityLevelRequest request,
        CancellationToken ct
    )
    {
        var command = new SetScarcityLevelCommand(
            new ToolId(request.ToolId),
            new LocationId(request.LocationId),
            (ScarcityLevel)request.Level
        );

        var result = await _setScarcity.ExecuteAsync(command, ct);
        if (result.IsSuccess)
            return Ok();

        return ToErrorResult(result.Error);
    }

    [HttpPost("remove-scarcity")]
    [Authorize(Policy = Permissions.ToolsManage)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<ActionResult> RemoveScarcity(
        RemoveScarcityLevelRequest request,
        CancellationToken ct
    )
    {
        var command = new RemoveScarcityLevelCommand(
            new ToolId(request.ToolId),
            new LocationId(request.LocationId)
        );

        var result = await _removeScarcity.ExecuteAsync(command, ct);
        if (result.IsSuccess)
            return Ok();

        return ToErrorResult(result.Error);
    }

    [HttpPost("loan")]
    [Authorize(Policy = Permissions.ToolsBorrow)]
    [ProducesResponseType(typeof(LoanCreatedResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult> Loan(LoanToolRequest request, CancellationToken ct)
    {
        var command = new LoanToolCommand(
            new InventoryItemId(request.ItemId),
            new MemberId(request.MemberId),
            ActorMemberId: await _currentMember.GetMemberIdAsync(ct),
            CanLoanForOthers: _currentUser.HasPermission(Permissions.ToolsOperate)
        );

        var result = await _loanTool.ExecuteAsync(command, ct);
        if (result.IsSuccess)
            return Created($"/api/loans/{result.Value.Value}", new LoanCreatedResponse(result.Value.Value));

        return ToErrorResult(result.Error);
    }

    [HttpPost("return")]
    [Authorize(Policy = Permissions.ToolsOperate)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult> Return(ReturnToolRequest request, CancellationToken ct)
    {
        var command = new ReturnToolCommand(
            new InventoryItemId(request.ItemId),
            (Condition)request.ReturnedCondition,
            await _currentMember.GetMemberIdAsync(ct),
            _currentUser.HasPermission(Permissions.LoansManage)
        );

        var result = await _returnTool.ExecuteAsync(command, ct);
        if (result.IsSuccess)
            return Ok();

        return ToErrorResult(result.Error);
    }

    [HttpPost("mark-for-repair")]
    [Authorize(Policy = Permissions.ToolsOperate)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<ActionResult> MarkForRepair(
        MarkToolForRepairRequest request,
        CancellationToken ct
    )
    {
        var forbidden = await ForbidActingForAnotherMember(
            request.ReportedById,
            "report a repair",
            ct);
        if (forbidden is not null)
            return forbidden;

        var command = new MarkToolForRepairCommand(
            new InventoryItemId(request.ItemId),
            new MemberId(request.ReportedById),
            request.Description
        );

        var result = await _markForRepair.ExecuteAsync(command, ct);
        if (result.IsSuccess)
            return Ok();

        return ToErrorResult(result.Error);
    }

    [HttpPost("complete-repair")]
    [Authorize(Policy = Permissions.ToolsOperate)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<ActionResult> CompleteRepair(
        CompleteRepairRequest request,
        CancellationToken ct
    )
    {
        var forbidden = await ForbidActingForAnotherMember(
            request.CompletedById,
            "complete a repair",
            ct);
        if (forbidden is not null)
            return forbidden;

        var command = new CompleteRepairCommand(
            new InventoryItemId(request.ItemId),
            new MemberId(request.CompletedById),
            (Condition)request.NewCondition
        );

        var result = await _completeRepair.ExecuteAsync(command, ct);
        if (result.IsSuccess)
            return Ok();

        return ToErrorResult(result.Error);
    }

    [HttpPost("mark-lost")]
    [Authorize(Policy = Permissions.ToolsOperate)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<ActionResult> MarkAsLost(MarkToolAsLostRequest request, CancellationToken ct)
    {
        var forbidden = await ForbidActingForAnotherMember(
            request.ReporterId,
            "mark a tool as lost",
            ct);
        if (forbidden is not null)
            return forbidden;

        var command = new MarkToolAsLostCommand(
            new InventoryItemId(request.ItemId),
            new MemberId(request.ReporterId)
        );

        var result = await _markAsLost.ExecuteAsync(command, ct);
        if (result.IsSuccess)
            return Ok();

        return ToErrorResult(result.Error);
    }

    private async Task<ActionResult?> ForbidActingForAnotherMember(
        int claimedMemberId,
        string action,
        CancellationToken ct)
    {
        if (_currentUser.HasPermission(Permissions.ToolsManage))
            return null;

        var actor = await _currentMember.GetMemberIdAsync(ct);
        if (actor is null || actor.Value != claimedMemberId)
            return StatusCode(
                StatusCodes.Status403Forbidden,
                new ErrorResponse(
                    "Forbidden",
                    $"You are not allowed to {action} on behalf of another member."));

        return null;
    }

    private ActionResult ForbiddenUnlinked() =>
        StatusCode(
            StatusCodes.Status403Forbidden,
            new ErrorResponse("Forbidden", "The signed-in account is not linked to a member."));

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
