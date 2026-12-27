using TSQR.Common.Errors;
using TSQR.ToolLibrary.Domain.Aggregates.MemberAggregate;

namespace TSQR.ToolLibrary.Domain.UnitTests;

public class MemberBorrowingEligibilityTests
{
    private static readonly MemberId AdminId = new(99);

    [Fact]
    public void EnsureEligibleToBorrow_VerifiedActiveMember_ReturnsSuccess()
    {
        var member = MakeMember();

        var result = member.EnsureEligibleToBorrow(
            outstandingFineBalance: 0m,
            activeOverdueLoanCount: 0);

        Assert.True(result.IsSuccess);
    }

    [Fact]
    public void EnsureEligibleToBorrow_AtFineLimit_ReturnsSuccess()
    {
        var member = MakeMember();

        var result = member.EnsureEligibleToBorrow(
            Member.MaxOutstandingFineBalance,
            activeOverdueLoanCount: 0);

        Assert.True(result.IsSuccess);
    }

    [Fact]
    public void EnsureEligibleToBorrow_OverFineLimit_ReturnsDomainError()
    {
        var member = MakeMember();

        var result = member.EnsureEligibleToBorrow(
            Member.MaxOutstandingFineBalance + 0.01m,
            activeOverdueLoanCount: 0);

        Assert.True(result.IsFailure);
        var error = Assert.IsType<DomainError>(result.Error);
        Assert.Equal("outstandingFineBalance", error.Code);
    }

    [Fact]
    public void EnsureEligibleToBorrow_WithOverdueLoan_ReturnsDomainError()
    {
        var member = MakeMember();

        var result = member.EnsureEligibleToBorrow(
            outstandingFineBalance: 0m,
            activeOverdueLoanCount: 1);

        Assert.True(result.IsFailure);
        var error = Assert.IsType<DomainError>(result.Error);
        Assert.Equal("activeOverdueLoanCount", error.Code);
    }

    [Fact]
    public void EnsureEligibleToBorrow_SuspendedMember_ReturnsDomainError()
    {
        var member = MakeMember(MemberStatus.Suspended);

        var result = member.EnsureEligibleToBorrow(
            outstandingFineBalance: 0m,
            activeOverdueLoanCount: 0);

        Assert.True(result.IsFailure);
        var error = Assert.IsType<DomainError>(result.Error);
        Assert.Equal("Status", error.Code);
    }

    [Fact]
    public void EnsureEligibleToBorrow_UnverifiedMember_ReturnsDomainError()
    {
        var member = MakeMember(isVerified: false);

        var result = member.EnsureEligibleToBorrow(
            outstandingFineBalance: 0m,
            activeOverdueLoanCount: 0);

        Assert.True(result.IsFailure);
        var error = Assert.IsType<DomainError>(result.Error);
        Assert.Equal("Status", error.Code);
    }

    [Theory]
    [InlineData(MembershipState.Applicant, false)]
    [InlineData(MembershipState.Verified, false)]
    [InlineData(MembershipState.Suspended, false)]
    [InlineData(MembershipState.Banned, false)]
    [InlineData(MembershipState.Active, true)]
    public void Only_an_Active_member_can_borrow(MembershipState state, bool eligible)
    {
        var member = MemberStateTransitionTests.InState(state);

        var result = member.EnsureEligibleToBorrow(0m, 0);

        Assert.Equal(eligible, result.IsSuccess);
        Assert.Equal(eligible, member.IsEligibleToBorrow());
        if (!eligible)
            Assert.IsType<DomainError>(result.Error);
    }

    [Theory]
    [InlineData(MemberStatus.Suspended, false, MembershipState.Applicant)]
    [InlineData(MemberStatus.NotSet, false, MembershipState.Applicant)]
    public void A_row_with_an_invalid_combination_gives_no_extra_rights(MemberStatus status, bool verified, MembershipState state)
    {
        var member = MemberStateTransitionTests.Load(status, verified);

        Assert.Equal(state, MemberStateTransitionTests.StateOf(member));
        Assert.False(member.IsEligibleToBorrow());
        Assert.True(member.EnsureEligibleToBorrow(0m, 0).IsFailure);
    }

    private static Member MakeMember(
        MemberStatus status = MemberStatus.Active,
        bool isVerified = true) =>
        Member.Create(
            new MemberId(1),
            "Alice",
            "",
            "Smith",
            30,
            "1 Main St",
            "alice@example.com",
            "555-0100",
            status,
            isVerified,
            isVerified ? AdminId : null,
            isVerified ? DateTime.UtcNow : null,
            communityId: 1);
}
