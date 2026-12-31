using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TSQR.Common.Authorization;
using TSQR.ToolLibrary.Application.Member.Commands;
using TSQR.ToolLibrary.WebApi.Controllers.Dtos;
using TSQR.ToolLibrary.WebApi.Security;

namespace TSQR.ToolLibrary.WebApi.Controllers;

[ApiController]
[Authorize] // state-changing member operations require an authenticated caller
[Route("api/members")]
public sealed class MembersCommandController(
    IInteractor<RegisterMemberCommand, Result<MemberId>> registerMember,
    IInteractor<RequestMemberAccessCommand, Result> requestAccess,
    IInteractor<ApproveMemberAccessCommand, Result> approveAccess,
    IInteractor<DenyMemberAccessCommand, Result> denyAccess,
    IInteractor<VerifyMemberCommand, Result> verifyMember,
    IInteractor<SuspendMemberCommand, Result> suspend,
    IInteractor<BanMemberCommand, Result> ban,
    IInteractor<ReinstateMemberCommand, Result> reinstate,
    IInteractor<LinkMemberAccountCommand, Result> linkAccount,
    ICurrentMemberResolver currentMember
) : ControllerBase
{
    [HttpPost("register")]
    [Authorize(Policy = Permissions.MembersRegister)]
    [ProducesResponseType(typeof(MemberId), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<MemberId>> Register(
        RegisterMemberRequest request,
        CancellationToken ct
    )
    {
        var record =
            request.MembershipStartDate.HasValue && request.MembershipType.HasValue
                ? MembershipRecord.Create(
                    request.MembershipStartDate.Value,
                    (MembershipType)request.MembershipType.Value
                )
                : null;

        var command = new RegisterMemberCommand(
            request.FirstName,
            request.MiddleName,
            request.LastName,
            request.Age ?? 0,
            request.Address ?? "",
            request.Email,
            request.PhoneNumber,
            (MemberStatus)request.Status,
            record
        );

        var result = await registerMember.ExecuteAsync(command, ct);
        if (result.IsSuccess)
            return Ok(result.Value);

        return ToErrorResult(result.Error);
    }

    [HttpPost("request-access")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<ActionResult> RequestAccess(
        RequestMemberAccessRequest request,
        CancellationToken ct
    )
    {
        var member = await currentMember.GetMemberIdAsync(ct);
        if (member is null)
            return ForbiddenUnlinked();

        var command = new RequestMemberAccessCommand(
            member,
            (IdentificationType)request.IdentificationType,
            request.IdentificationReference
        );

        var result = await requestAccess.ExecuteAsync(command, ct);
        if (result.IsSuccess)
            return Ok();

        return ToErrorResult(result.Error);
    }

    [HttpPost("approve-access")]
    [Authorize(Policy = Permissions.MembersManage)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<ActionResult> ApproveAccess(
        ApproveMemberAccessRequest request,
        CancellationToken ct
    )
    {
        var admin = await currentMember.GetMemberIdAsync(ct);
        if (admin is null)
            return ForbiddenUnlinked();

        var command = new ApproveMemberAccessCommand(new MemberId(request.MemberId), admin);

        var result = await approveAccess.ExecuteAsync(command, ct);
        if (result.IsSuccess)
            return Ok();

        return ToErrorResult(result.Error);
    }

    [HttpPost("deny-access")]
    [Authorize(Policy = Permissions.MembersManage)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<ActionResult> DenyAccess(
        DenyMemberAccessRequest request,
        CancellationToken ct
    )
    {
        var command = new DenyMemberAccessCommand(new MemberId(request.MemberId));

        var result = await denyAccess.ExecuteAsync(command, ct);
        if (result.IsSuccess)
            return Ok();

        return ToErrorResult(result.Error);
    }

    [HttpPost("verify")]
    [Authorize(Policy = Permissions.MembersManage)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<ActionResult> Verify(VerifyMemberRequest request, CancellationToken ct)
    {
        var admin = await currentMember.GetMemberIdAsync(ct);
        if (admin is null)
            return ForbiddenUnlinked();

        var command = new VerifyMemberCommand(new MemberId(request.MemberId), admin);

        var result = await verifyMember.ExecuteAsync(command, ct);
        if (result.IsSuccess)
            return Ok();

        return ToErrorResult(result.Error);
    }

    [HttpPost("suspend")]
    [Authorize(Policy = Permissions.MembersManage)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<ActionResult> Suspend(SuspendMemberRequest request, CancellationToken ct)
    {
        var command = new SuspendMemberCommand(new MemberId(request.MemberId));

        var result = await suspend.ExecuteAsync(command, ct);
        if (result.IsSuccess)
            return Ok();

        return ToErrorResult(result.Error);
    }

    [HttpPost("ban")]
    [Authorize(Policy = Permissions.MembersManage)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<ActionResult> Ban(BanMemberRequest request, CancellationToken ct)
    {
        var command = new BanMemberCommand(new MemberId(request.MemberId));

        var result = await ban.ExecuteAsync(command, ct);
        if (result.IsSuccess)
            return Ok();

        return ToErrorResult(result.Error);
    }

    [HttpPost("link-account")]
    [Authorize(Policy = Permissions.MembersManage)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<ActionResult> LinkAccount(
        LinkMemberAccountRequest request,
        CancellationToken ct
    )
    {
        var command = new LinkMemberAccountCommand(
            new MemberId(request.MemberId),
            request.AuthSubject);

        var result = await linkAccount.ExecuteAsync(command, ct);
        if (result.IsSuccess)
            return Ok();

        return ToErrorResult(result.Error);
    }

    [HttpPost("reinstate")]
    [Authorize(Policy = Permissions.MembersManage)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<ActionResult> Reinstate(ReinstateMemberRequest request, CancellationToken ct)
    {
        var command = new ReinstateMemberCommand(new MemberId(request.MemberId));

        var result = await reinstate.ExecuteAsync(command, ct);
        if (result.IsSuccess)
            return Ok();

        return ToErrorResult(result.Error);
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
            _ => BadRequest(new ErrorResponse(error.Code, error.Message)),
        };
    }
}
