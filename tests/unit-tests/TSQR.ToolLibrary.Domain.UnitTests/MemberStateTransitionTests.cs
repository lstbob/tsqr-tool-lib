using TSQR.Common.Errors;
using TSQR.Common.Results;
using TSQR.ToolLibrary.Domain.Aggregates.MemberAggregate;
using TSQR.ToolLibrary.Domain.Events;

namespace TSQR.ToolLibrary.Domain.UnitTests;

public class MemberStateTransitionTests
{
    private static readonly MemberId AdminId = new(99);

    [Fact]
    public void Reinstate_SuspendedMember_ActivatesMember()
    {
        var member = MakeMember(MemberStatus.Suspended);

        var result = member.Reinstate();

        Assert.True(result.IsSuccess);
        Assert.Equal(MemberStatus.Active, member.Status);
    }

    [Fact]
    public void Reinstate_BannedMember_IsRejectedAndLeavesStatusBanned()
    {
        var member = MakeMember(MemberStatus.Banned);

        var result = member.Reinstate();

        Assert.True(result.IsFailure);
        var error = Assert.IsType<DomainError>(result.Error);
        Assert.Equal("Status", error.Code);
        Assert.Equal(MemberStatus.Banned, member.Status);
    }

    [Fact]
    public void Reinstate_ActiveMember_IsRejected()
    {
        var member = MakeMember(MemberStatus.Active);

        var result = member.Reinstate();

        Assert.True(result.IsFailure);
        Assert.IsType<DomainError>(result.Error);
        Assert.Equal(MemberStatus.Active, member.Status);
    }

    internal static Member Load(
        MemberStatus status,
        bool isVerified,
        AccessRequestStatus access = AccessRequestStatus.NotSet,
        string firstName = "Alice",
        string address = "1 Main St") =>
        Member.Create(
            new MemberId(1),
            firstName,
            "Q",
            "Smith",
            30,
            address,
            "alice@example.com",
            "555-0100",
            status,
            isVerified,
            isVerified ? AdminId : null,
            isVerified ? DateTime.UtcNow : null,
            accessRequestStatus: access,
            communityId: 1);

    internal static Member InState(MembershipState state) => state switch
    {
        MembershipState.Applicant => Load(MemberStatus.Active, false),
        MembershipState.Verified => Load(MemberStatus.NotSet, true),
        MembershipState.Active => Load(MemberStatus.Active, true),
        MembershipState.Suspended => Load(MemberStatus.Suspended, true),
        MembershipState.Banned => Load(MemberStatus.Banned, true),
        _ => throw new ArgumentOutOfRangeException(nameof(state))
    };

    internal static MembershipState StateOf(Member m)
    {
        if (m.Status == MemberStatus.Banned) return MembershipState.Banned;
        if (m.Status == MemberStatus.Suspended && m.IsVerified) return MembershipState.Suspended;
        if (m.Status == MemberStatus.Active && m.IsVerified) return MembershipState.Active;
        if (m.Status == MemberStatus.NotSet && m.IsVerified) return MembershipState.Verified;
        if (m.Status == MemberStatus.Active && !m.IsVerified) return MembershipState.Applicant;
        throw new InvalidOperationException("Status and IsVerified are not a valid membership state.");
    }

    private static Identification Id() =>
        Identification.Create(IdentificationType.PictureIdentification, "AB123").Value;

    private static Result Run(Member m, string transition) => transition switch
    {
        "verify" => m.Verify(AdminId),
        "activate" => m.Activate(),
        "suspend" => m.Suspend(),
        "reinstate" => m.Reinstate(),
        "ban" => m.Ban(),
        "request access" => m.RequestAccess(Id()),
        "approve access" => m.ApproveAccess(AdminId),
        "deny access" => m.DenyAccess(),
        _ => throw new ArgumentException(transition)
    };

    private static Member NewMember(MemberStatus status, out Result<Member> result)
    {
        result = Member.Create("Alice", "", "Smith", 30, "1 Main St", "alice@example.com", "555-0100", status, communityId: 1);
        return result.IsSuccess ? result.Value : null!;
    }

    [Fact]
    public void A_new_member_starts_as_an_Applicant()
    {
        var member = NewMember(MemberStatus.Active, out var result);

        Assert.True(result.IsSuccess);
        Assert.Equal(MembershipState.Applicant, StateOf(member));
    }

    [Fact]
    public void The_membership_state_has_exactly_five_values()
    {
        Assert.Equal(
            new[] { "Applicant", "Verified", "Active", "Suspended", "Banned" }.OrderBy(x => x),
            Enum.GetNames<MembershipState>().OrderBy(x => x));
    }

    [Fact]
    public void Verifying_an_Applicant()
    {
        var member = InState(MembershipState.Applicant);

        var result = member.Verify(AdminId);

        Assert.True(result.IsSuccess);
        Assert.Equal(MembershipState.Verified, StateOf(member));
        Assert.IsType<MemberVerifiedEvent>(Assert.Single(member.DomainEvents));
    }

    [Fact]
    public void Activating_a_Verified_member()
    {
        var member = InState(MembershipState.Verified);

        Assert.True(member.Activate().IsSuccess);
        Assert.Equal(MembershipState.Active, StateOf(member));
    }

    [Fact]
    public void Suspending_an_Active_member()
    {
        var member = InState(MembershipState.Active);

        Assert.True(member.Suspend().IsSuccess);
        Assert.Equal(MembershipState.Suspended, StateOf(member));
    }

    [Fact]
    public void Reinstating_a_Suspended_member()
    {
        var member = InState(MembershipState.Suspended);

        Assert.True(member.Reinstate().IsSuccess);
        Assert.Equal(MembershipState.Active, StateOf(member));
    }

    [Theory]
    [InlineData(MembershipState.Applicant)]
    [InlineData(MembershipState.Verified)]
    [InlineData(MembershipState.Active)]
    [InlineData(MembershipState.Suspended)]
    public void Banning_a_member_that_is_not_Banned(MembershipState state)
    {
        var member = InState(state);

        Assert.True(member.Ban().IsSuccess);
        Assert.Equal(MembershipState.Banned, StateOf(member));
    }

    [Theory]
    [InlineData(MembershipState.Applicant, "activate")]
    [InlineData(MembershipState.Applicant, "suspend")]
    [InlineData(MembershipState.Applicant, "reinstate")]
    [InlineData(MembershipState.Verified, "verify")]
    [InlineData(MembershipState.Verified, "suspend")]
    [InlineData(MembershipState.Verified, "reinstate")]
    [InlineData(MembershipState.Active, "verify")]
    [InlineData(MembershipState.Active, "activate")]
    [InlineData(MembershipState.Active, "reinstate")]
    [InlineData(MembershipState.Verified, "request access")]
    [InlineData(MembershipState.Active, "request access")]
    [InlineData(MembershipState.Suspended, "request access")]
    [InlineData(MembershipState.Suspended, "verify")]
    [InlineData(MembershipState.Suspended, "activate")]
    [InlineData(MembershipState.Suspended, "suspend")]
    public void A_transition_the_state_does_not_allow_is_rejected(MembershipState state, string transition)
    {
        var member = InState(state);
        var status = member.Status;
        var verified = member.IsVerified;
        var admin = member.VerifiedByAdminId;

        var result = Run(member, transition);

        Assert.True(result.IsFailure);
        Assert.IsType<DomainError>(result.Error);
        Assert.Equal(state, StateOf(member));
        Assert.Equal(status, member.Status);
        Assert.Equal(verified, member.IsVerified);
        Assert.Equal(admin, member.VerifiedByAdminId);
        Assert.Empty(member.DomainEvents);
    }

    [Theory]
    [InlineData("verify")]
    [InlineData("activate")]
    [InlineData("suspend")]
    [InlineData("reinstate")]
    [InlineData("ban")]
    [InlineData("request access")]
    [InlineData("approve access")]
    [InlineData("deny access")]
    public void A_Banned_member_rejects_every_transition(string transition)
    {
        var member = Load(MemberStatus.Banned, true, AccessRequestStatus.Pending);

        var result = Run(member, transition);

        Assert.True(result.IsFailure);
        Assert.IsType<DomainError>(result.Error);
        Assert.Equal(MembershipState.Banned, StateOf(member));
        Assert.Equal(AccessRequestStatus.Pending, member.AccessRequestStatus);
        Assert.Empty(member.DomainEvents);
    }

    [Fact]
    public void Approving_a_pending_access_request()
    {
        var member = Load(MemberStatus.Active, false, AccessRequestStatus.Pending);

        var result = member.ApproveAccess(AdminId);

        Assert.True(result.IsSuccess);
        Assert.Equal(MembershipState.Active, StateOf(member));
        Assert.Equal(AccessRequestStatus.Approved, member.AccessRequestStatus);
    }

    [Theory]
    [InlineData(MemberStatus.Active, false, MembershipState.Applicant)]
    [InlineData(MemberStatus.NotSet, true, MembershipState.Verified)]
    [InlineData(MemberStatus.Active, true, MembershipState.Active)]
    [InlineData(MemberStatus.Suspended, true, MembershipState.Suspended)]
    [InlineData(MemberStatus.Banned, true, MembershipState.Banned)]
    [InlineData(MemberStatus.Banned, false, MembershipState.Banned)]
    public void The_state_is_derived_from_the_stored_columns(MemberStatus status, bool verified, MembershipState state)
    {
        var member = Load(status, verified);

        Assert.Equal(state, StateOf(member));
    }

    [Theory]
    [InlineData(MembershipState.Applicant, MemberStatus.Active, false)]
    [InlineData(MembershipState.Verified, MemberStatus.NotSet, true)]
    [InlineData(MembershipState.Active, MemberStatus.Active, true)]
    [InlineData(MembershipState.Suspended, MemberStatus.Suspended, true)]
    [InlineData(MembershipState.Banned, MemberStatus.Banned, true)]
    public void The_state_is_written_to_the_columns(MembershipState state, MemberStatus status, bool verified)
    {
        var member = InState(state);

        Assert.Equal(state, StateOf(member));
        Assert.Equal(status, member.Status);
        Assert.Equal(verified, member.IsVerified);
    }

    [Fact]
    public void Transitions_do_not_change_the_person_data()
    {
        var member = Load(MemberStatus.Active, true, firstName: "Alice", address: "1 Main St");

        Assert.True(member.Suspend().IsSuccess);
        Assert.True(member.Reinstate().IsSuccess);
        Assert.True(member.Ban().IsSuccess);

        Assert.Equal("Alice", member.FirstName);
        Assert.Equal("Q", member.MiddleName);
        Assert.Equal("Smith", member.LastName);
        Assert.Equal(30, member.Age);
        Assert.Equal("1 Main St", member.Address);
        Assert.Equal("alice@example.com", member.Email);
        Assert.Equal("555-0100", member.PhoneNumber);
    }

    [Fact]
    public void A_new_member_cannot_start_Suspended()
    {
        NewMember(MemberStatus.Suspended, out var result);

        Assert.True(result.IsFailure);
        Assert.IsType<ValidationError>(result.Error);
    }

    private static Member MakeMember(MemberStatus status) =>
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
            isVerified: true,
            AdminId,
            DateTime.UtcNow,
            communityId: 1);
}
