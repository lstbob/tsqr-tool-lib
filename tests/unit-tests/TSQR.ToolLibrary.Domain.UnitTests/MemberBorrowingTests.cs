using Microsoft.AspNetCore.Http;
using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TSQR.Common.Authorization;
using TSQR.Common.Errors;
using TSQR.Common.Interactors;
using TSQR.Common.Results;
using TSQR.ToolLibrary.Application.Loan.Commands;
using TSQR.ToolLibrary.Application.Security;
using TSQR.ToolLibrary.Domain.Aggregates.InventoryAggregate;
using TSQR.ToolLibrary.Domain.Aggregates.MemberAggregate;
using TSQR.ToolLibrary.WebApi.Controllers;
using TSQR.ToolLibrary.WebApi.Controllers.Dtos;
using TSQR.ToolLibrary.WebApi.Security;

namespace TSQR.ToolLibrary.Domain.UnitTests;

public class MemberBorrowingTests
{
    private const int CallerMemberId = 7;
    private const int OtherMemberId = 8;
    private const int ItemId = 1;

    [Fact]
    public void Loan_without_tools_borrow_returns_403()
    {
        var loan = typeof(ToolsCommandController).GetMethod(nameof(ToolsCommandController.Loan))!;

        var policies = loan.GetCustomAttributes<AuthorizeAttribute>().Select(a => a.Policy).ToList();

        Assert.Equal(new[] { Permissions.ToolsBorrow }, policies);
        Assert.NotEqual(Permissions.ToolsOperate, policies.Single());
    }

    [Fact]
    public void Loan_declares_a_forbidden_response()
    {
        var loan = typeof(ToolsCommandController).GetMethod(nameof(ToolsCommandController.Loan))!;

        var statuses = loan.GetCustomAttributes<ProducesResponseTypeAttribute>().Select(a => a.StatusCode);

        Assert.Contains(StatusCodes.Status403Forbidden, statuses);
    }

    [Fact]
    public async Task Loan_for_self_with_only_tools_borrow_returns_200()
    {
        var interactor = new GuardedLoanInteractor();
        var controller = CreateController(interactor, CallerMemberId, Permissions.ToolsBorrow);

        var result = await controller.Loan(new LoanToolRequest(ItemId, CallerMemberId), CancellationToken.None);

        Assert.IsType<OkResult>(result);
        Assert.False(interactor.Received!.CanLoanForOthers);
    }

    [Fact]
    public async Task Loan_for_other_member_with_only_tools_borrow_returns_403()
    {
        var interactor = new GuardedLoanInteractor();
        var controller = CreateController(interactor, CallerMemberId, Permissions.ToolsBorrow);

        var result = await controller.Loan(new LoanToolRequest(ItemId, OtherMemberId), CancellationToken.None);

        AssertForbidden(result);
        Assert.False(interactor.LoanCreated);
    }

    [Fact]
    public async Task Loan_for_other_member_with_tools_borrow_and_tools_operate_returns_200()
    {
        var interactor = new GuardedLoanInteractor();
        var controller = CreateController(
            interactor, CallerMemberId, Permissions.ToolsBorrow, Permissions.ToolsOperate);

        var result = await controller.Loan(new LoanToolRequest(ItemId, OtherMemberId), CancellationToken.None);

        Assert.IsType<OkResult>(result);
        Assert.True(interactor.LoanCreated);
    }

    [Fact]
    public async Task Loan_for_other_member_with_members_manage_but_no_tools_operate_returns_403()
    {
        var interactor = new GuardedLoanInteractor();
        var controller = CreateController(
            interactor, CallerMemberId, Permissions.ToolsBorrow, Permissions.MembersManage);

        var result = await controller.Loan(new LoanToolRequest(ItemId, OtherMemberId), CancellationToken.None);

        AssertForbidden(result);
        Assert.False(interactor.LoanCreated);
    }

    private static void AssertForbidden(ActionResult result)
    {
        var objectResult = Assert.IsType<ObjectResult>(result);
        Assert.Equal(StatusCodes.Status403Forbidden, objectResult.StatusCode);
    }

    private static ToolsCommandController CreateController(
        IInteractor<LoanToolCommand, Result> loan,
        int actorMemberId,
        params string[] permissions) =>
        new(
            null!, null!, null!, null!, null!,
            loan,
            null!, null!, null!, null!,
            new FakeCurrentUser(permissions),
            new FakeCurrentMember(actorMemberId));

    private sealed class GuardedLoanInteractor : IInteractor<LoanToolCommand, Result>
    {
        public LoanToolCommand? Received { get; private set; }

        public bool LoanCreated { get; private set; }

        public Task<Result> ExecuteAsync(LoanToolCommand command, CancellationToken cancellationToken)
        {
            Received = command;
            var access = AccessGuard.EnsureActingFor(
                command.MemberId, command.ActorMemberId, command.CanLoanForOthers, "loan a tool");
            if (access.IsFailure)
                return Task.FromResult<Result>(access.Error);

            LoanCreated = true;
            return Task.FromResult(Result.Success());
        }
    }

    private sealed class FakeCurrentUser(string[] permissions) : ICurrentUser
    {
        public string? Subject => "subject";

        public string? Email => null;

        public bool HasPermission(string permission) => permissions.Contains(permission);
    }

    private sealed class FakeCurrentMember(int memberId) : ICurrentMemberResolver
    {
        public Task<MemberId?> GetMemberIdAsync(CancellationToken ct = default) =>
            Task.FromResult<MemberId?>(new MemberId(memberId));
    }
}
