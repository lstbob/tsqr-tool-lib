using Microsoft.AspNetCore.Mvc;
using TSQR.Common.Authorization;
using TSQR.Common.Interactors;
using TSQR.ToolLibrary.Domain.Aggregates.MemberAggregate;
using TSQR.ToolLibrary.WebApi.Controllers;
using TSQR.ToolLibrary.WebApi.Controllers.Dtos;
using TSQR.ToolLibrary.WebApi.Queries;
using TSQR.ToolLibrary.WebApi.Security;

namespace TSQR.ToolLibrary.Domain.UnitTests;

public class LoansReadControllerTests
{
    private const int CallerMemberId = 7;

    [Fact]
    public async Task Staff_with_loans_manage_read_all_loans_of_the_community()
    {
        var list = new RecordingList();
        var controller = CreateController(list, new RecordingById(null), CallerMemberId, Permissions.LoansManage);

        await controller.List(null, null, null, 1, 20, CancellationToken.None);

        Assert.True(list.Received!.Viewer.CanReadAll);
    }

    [Fact]
    public async Task A_member_without_loans_manage_reads_only_their_own_loans()
    {
        var list = new RecordingList();
        var controller = CreateController(list, new RecordingById(null), CallerMemberId);

        await controller.List(null, null, null, 1, 20, CancellationToken.None);

        Assert.False(list.Received!.Viewer.CanReadAll);
        Assert.Equal(CallerMemberId, list.Received.Viewer.MemberId);
    }

    [Fact]
    public async Task An_unlinked_caller_without_loans_manage_reads_no_loans()
    {
        var list = new RecordingList();
        var controller = CreateController(list, new RecordingById(null), null);

        await controller.List(null, null, null, 1, 20, CancellationToken.None);

        Assert.False(list.Received!.Viewer.CanReadAll);
        Assert.Null(list.Received.Viewer.MemberId);
    }

    [Fact]
    public async Task List_filters_and_paging_reach_the_loans_query_unchanged()
    {
        var list = new RecordingList();
        var controller = CreateController(list, new RecordingById(null), 3, Permissions.LoansManage);

        await controller.List(9, 5, 2, 3, 10, CancellationToken.None);

        var query = list.Received!;
        Assert.Equal(9, query.MemberId);
        Assert.Equal(5, query.ToolId);
        Assert.Equal(2, query.Status);
        Assert.Equal(3, query.Page);
        Assert.Equal(10, query.PageSize);
    }

    [Fact]
    public async Task Reading_a_loan_that_the_query_cannot_see_is_not_found()
    {
        var byId = new RecordingById(null);
        var controller = CreateController(new RecordingList(), byId, CallerMemberId);

        var result = await GetAsync(controller, 99);

        Assert.IsType<NotFoundResult>(result.Result);
        Assert.Equal(99, byId.Received!.Id);
    }

    [Fact]
    public async Task Reading_a_visible_loan_returns_it_with_the_callers_scope()
    {
        var loan = MakeLoan(42, CallerMemberId);
        var byId = new RecordingById(loan);
        var controller = CreateController(new RecordingList(), byId, CallerMemberId);

        var result = await GetAsync(controller, 42);

        Assert.Equal(loan, result.Value ?? (result.Result as OkObjectResult)?.Value);
        Assert.False(byId.Received!.Viewer.CanReadAll);
        Assert.Equal(CallerMemberId, byId.Received.Viewer.MemberId);
    }

    private static async Task<ActionResult<LoanListItem>> GetAsync(LoansReadController controller, int id)
    {
        var get = typeof(LoansReadController).GetMethod(nameof(LoansReadController.Get))!;
        object?[] args = get.GetParameters().Length == 1
            ? [id]
            : [id, CancellationToken.None];
        return await (Task<ActionResult<LoanListItem>>)get.Invoke(controller, args)!;
    }

    private static LoansReadController CreateController(
        IInteractor<GetLoansQuery, PagedResult<LoanListItem>> list,
        IInteractor<GetLoanByIdQuery, LoanListItem?> byId,
        int? memberId,
        params string[] permissions) =>
        new(list, byId, new FakeCurrentUser(permissions), new FakeCurrentMember(memberId));

    private static LoanListItem MakeLoan(int id, int memberId) =>
        new(
            Id: id,
            LoanId: id,
            ItemId: 1,
            ToolId: 1,
            ToolModel: "Drill",
            SerialNumber: "SN-1",
            MemberId: memberId,
            MemberName: "Alice Smith",
            CheckoutDate: new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc),
            DueDate: new DateTime(2026, 12, 8, 0, 0, 0, DateTimeKind.Utc),
            ReturnedDate: null,
            Status: 1,
            StatusName: "Active",
            RenewalCount: 0,
            FineAccrued: 0m);

    private sealed class RecordingList : IInteractor<GetLoansQuery, PagedResult<LoanListItem>>
    {
        public GetLoansQuery? Received { get; private set; }

        public Task<PagedResult<LoanListItem>> ExecuteAsync(GetLoansQuery query, CancellationToken cancellationToken)
        {
            Received = query;
            return Task.FromResult(new PagedResult<LoanListItem>([], 0, query.Page, query.PageSize));
        }
    }

    private sealed class RecordingById(LoanListItem? loan) : IInteractor<GetLoanByIdQuery, LoanListItem?>
    {
        public GetLoanByIdQuery? Received { get; private set; }

        public Task<LoanListItem?> ExecuteAsync(GetLoanByIdQuery query, CancellationToken cancellationToken)
        {
            Received = query;
            return Task.FromResult(loan);
        }
    }

    private sealed class FakeCurrentUser(string[] permissions) : ICurrentUser
    {
        public string? Subject => "subject";

        public string? Email => null;

        public bool HasPermission(string permission) => permissions.Contains(permission);
    }

    private sealed class FakeCurrentMember(int? memberId) : ICurrentMemberResolver
    {
        public Task<MemberId?> GetMemberIdAsync(CancellationToken ct = default) =>
            Task.FromResult<MemberId?>(memberId is null ? null : new MemberId(memberId.Value));
    }
}
