using Microsoft.Extensions.Logging.Abstractions;
using TSQR.Common.Errors;
using TSQR.ToolLibrary.Application;
using TSQR.ToolLibrary.Application.Fines.Commands;
using TSQR.ToolLibrary.Domain.Aggregates.FineAccountAggregate;
using TSQR.ToolLibrary.Domain.Aggregates.LoanAggregate;
using TSQR.ToolLibrary.Domain.Aggregates.MemberAggregate;

namespace TSQR.ToolLibrary.Domain.UnitTests;

public class WaiveFineCommandHandlerTests
{
    private static readonly MemberId Holder = new(7);
    private static readonly MemberId Staff = new(99);

    [Fact]
    public async Task A_waiver_lowers_the_balance_and_saves_through_the_orchestrator()
    {
        var account = AccountWithBalance(10m);
        var (handler, accounts, uow) = Create(account, memberExists: true);

        var result = await handler.ExecuteAsync(
            new WaiveFineCommand(Holder, 5m, "Goodwill", Staff), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(5m, account.Balance.Amount);
        Assert.Same(account, Assert.Single(accounts.Updated));
        Assert.Equal(1, uow.SaveCount);
        var entry = account.Entries.Last();
        Assert.Equal(FineLedgerEntryKind.Waived, entry.Kind);
        Assert.Equal("Goodwill", entry.Reason);
    }

    [Fact]
    public async Task A_waiver_for_a_member_outside_the_community_is_not_found()
    {
        var (handler, accounts, uow) = Create(AccountWithBalance(10m), memberExists: false);

        var result = await handler.ExecuteAsync(
            new WaiveFineCommand(new MemberId(99), 5m, "Goodwill", Staff), CancellationToken.None);

        Assert.IsType<NotFoundError>(result.Error);
        Assert.Empty(accounts.Updated);
        Assert.Equal(0, uow.SaveCount);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task A_waiver_without_a_reason_is_a_validation_error(string reason)
    {
        var account = AccountWithBalance(10m);
        var (handler, accounts, uow) = Create(account, memberExists: true);

        var result = await handler.ExecuteAsync(
            new WaiveFineCommand(Holder, 5m, reason, Staff), CancellationToken.None);

        Assert.Equal("reason", Assert.IsType<ValidationError>(result.Error).Code);
        Assert.Equal(10m, account.Balance.Amount);
        Assert.Equal(0, uow.SaveCount);
    }

    [Fact]
    public async Task A_waiver_without_a_reason_for_a_member_without_an_account_is_a_validation_error()
    {
        var (handler, _, _) = Create(null, memberExists: true);

        var result = await handler.ExecuteAsync(
            new WaiveFineCommand(Holder, 5m, "", Staff), CancellationToken.None);

        Assert.Equal("reason", Assert.IsType<ValidationError>(result.Error).Code);
    }

    [Fact]
    public async Task A_waiver_reason_of_501_characters_is_a_validation_error()
    {
        var (handler, accounts, _) = Create(AccountWithBalance(10m), memberExists: true);

        var result = await handler.ExecuteAsync(
            new WaiveFineCommand(Holder, 5m, new string('x', 501), Staff), CancellationToken.None);

        Assert.Equal("reason", Assert.IsType<ValidationError>(result.Error).Code);
        Assert.Empty(accounts.Updated);
    }

    [Fact]
    public async Task A_waiver_above_the_balance_is_a_domain_error_and_the_balance_is_unchanged()
    {
        var account = AccountWithBalance(10m);
        var (handler, accounts, uow) = Create(account, memberExists: true);

        var result = await handler.ExecuteAsync(
            new WaiveFineCommand(Holder, 12m, "Goodwill", Staff), CancellationToken.None);

        Assert.Equal("amount", Assert.IsType<DomainError>(result.Error).Code);
        Assert.Equal(10m, account.Balance.Amount);
        Assert.Empty(accounts.Updated);
        Assert.Equal(0, uow.SaveCount);
    }

    [Fact]
    public async Task A_waiver_for_a_member_without_a_fine_account_is_a_domain_error()
    {
        var (handler, _, uow) = Create(null, memberExists: true);

        var result = await handler.ExecuteAsync(
            new WaiveFineCommand(Holder, 5m, "Goodwill", Staff), CancellationToken.None);

        Assert.Equal("amount", Assert.IsType<DomainError>(result.Error).Code);
        Assert.Equal(0, uow.SaveCount);
    }

    private static (WaiveFineCommandHandler Handler, FakeFineAccountRepository Accounts, CountingUnitOfWork Uow) Create(
        FineAccount? account, bool memberExists)
    {
        var accounts = new FakeFineAccountRepository(account);
        var uow = new CountingUnitOfWork();
        var orchestrator = new DomainEventOrchestrator(
            uow, new RecordingEventDispatcher(), new DomainEventCollector(), NullLogger<DomainEventOrchestrator>.Instance);
        var members = new MemberLookup(memberExists ? Holder : null);
        return (new WaiveFineCommandHandler(members, accounts, orchestrator), accounts, uow);
    }

    private static FineAccount AccountWithBalance(decimal balance)
    {
        var account = FineAccount.Create(Holder, 1, "EUR").Value;
        Assert.True(account.Accrue(new LoanId(1), Money.Create(balance, "EUR").Value, DateTime.UtcNow).IsSuccess);
        return account;
    }
}
