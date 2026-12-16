using Microsoft.Extensions.Logging.Abstractions;
using TSQR.Common.Errors;
using TSQR.ToolLibrary.Application;
using TSQR.ToolLibrary.Application.Fines.Commands;
using TSQR.ToolLibrary.Domain.Aggregates.FineAccountAggregate;
using TSQR.ToolLibrary.Domain.Aggregates.LoanAggregate;
using TSQR.ToolLibrary.Domain.Aggregates.MemberAggregate;

namespace TSQR.ToolLibrary.Domain.UnitTests;

public class PayFineCommandHandlerTests
{
    private static readonly MemberId Holder = new(7);
    private static readonly MemberId Staff = new(99);

    [Fact]
    public async Task A_payment_lowers_the_balance_and_saves_through_the_orchestrator()
    {
        var account = AccountWithBalance(10m);
        var (handler, accounts, uow) = Create(account, memberExists: true);

        var result = await handler.ExecuteAsync(new PayFineCommand(Holder, 4m, Staff), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(6m, account.Balance.Amount);
        Assert.Same(account, Assert.Single(accounts.Updated));
        Assert.Equal(1, uow.SaveCount);
        Assert.Equal(Staff, account.Entries.Last().RecordedBy);
    }

    [Fact]
    public async Task A_payment_for_a_member_outside_the_community_is_not_found()
    {
        var (handler, accounts, uow) = Create(AccountWithBalance(10m), memberExists: false);

        var result = await handler.ExecuteAsync(new PayFineCommand(new MemberId(99), 5m, Staff), CancellationToken.None);

        Assert.IsType<NotFoundError>(result.Error);
        Assert.Empty(accounts.Updated);
        Assert.Equal(0, uow.SaveCount);
    }

    [Fact]
    public async Task A_payment_for_a_member_without_a_fine_account_is_a_domain_error()
    {
        var (handler, accounts, uow) = Create(null, memberExists: true);

        var result = await handler.ExecuteAsync(new PayFineCommand(Holder, 5m, Staff), CancellationToken.None);

        Assert.Equal("amount", Assert.IsType<DomainError>(result.Error).Code);
        Assert.Empty(accounts.Updated);
        Assert.Equal(0, uow.SaveCount);
    }

    [Theory]
    [InlineData("-1.00")]
    [InlineData("1.005")]
    public async Task An_invalid_amount_is_a_validation_error(string amount)
    {
        var account = AccountWithBalance(10m);
        var (handler, accounts, uow) = Create(account, memberExists: true);

        var result = await handler.ExecuteAsync(
            new PayFineCommand(Holder, decimal.Parse(amount, System.Globalization.CultureInfo.InvariantCulture), Staff),
            CancellationToken.None);

        Assert.Equal("amount", Assert.IsType<ValidationError>(result.Error).Code);
        Assert.Equal(10m, account.Balance.Amount);
        Assert.Equal(0, uow.SaveCount);
    }

    [Theory]
    [InlineData("0.00")]
    [InlineData("10.01")]
    public async Task A_payment_of_zero_or_above_the_balance_is_rejected_and_the_balance_is_unchanged(string amount)
    {
        var account = AccountWithBalance(10m);
        var (handler, accounts, uow) = Create(account, memberExists: true);

        var result = await handler.ExecuteAsync(
            new PayFineCommand(Holder, decimal.Parse(amount, System.Globalization.CultureInfo.InvariantCulture), Staff),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(10m, account.Balance.Amount);
        Assert.Empty(accounts.Updated);
        Assert.Equal(0, uow.SaveCount);
    }

    private static (PayFineCommandHandler Handler, FakeFineAccountRepository Accounts, CountingUnitOfWork Uow) Create(
        FineAccount? account, bool memberExists)
    {
        var accounts = new FakeFineAccountRepository(account);
        var uow = new CountingUnitOfWork();
        var orchestrator = new DomainEventOrchestrator(
            uow, new RecordingEventDispatcher(), new DomainEventCollector(), NullLogger<DomainEventOrchestrator>.Instance);
        var members = new MemberLookup(memberExists ? Holder : null);
        return (new PayFineCommandHandler(members, accounts, orchestrator), accounts, uow);
    }

    private static FineAccount AccountWithBalance(decimal balance)
    {
        var account = FineAccount.Create(Holder, 1, "EUR").Value;
        Assert.True(account.Accrue(new LoanId(1), Money.Create(balance, "EUR").Value, DateTime.UtcNow).IsSuccess);
        return account;
    }
}

internal sealed class MemberLookup(MemberId? existing) : IRepository<Member, MemberId>
{
    public Task<Member?> GetByIdAsync(MemberId id, CancellationToken cancellationToken = default) =>
        Task.FromResult<Member?>(existing is not null && existing.Equals(id) ? MakeMember(id) : null);

    public Task AddAsync(Member entity, CancellationToken cancellationToken = default) => Task.CompletedTask;

    public void Update(Member entity) { }

    public void Delete(Member entity) { }

    private static Member MakeMember(MemberId id) =>
        Member.Create(
            id, "Alice", "", "Smith", 30, "1 Main St", "alice@example.com", "555-0100",
            MemberStatus.Active, isVerified: true, verifiedByAdminId: new MemberId(99),
            verificationDate: DateTime.UtcNow, communityId: 1);
}
