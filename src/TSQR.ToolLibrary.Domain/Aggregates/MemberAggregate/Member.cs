namespace TSQR.ToolLibrary.Domain.Aggregates.MemberAggregate;

public class Member : Entity<MemberId>, IAggregateRoot
{
    private Member(
        MemberId id,
        string firstName,
        string middleName,
        string lastName,
        int age,
        string address,
        string email,
        string phoneNumber,
        MemberStatus status,
        bool isVerified,
        MemberId? verifiedByAdminId,
        DateTime? verificationDate,
        MembershipRecord? record = null,
        Identification? identification = null,
        AccessRequestStatus accessRequestStatus = AccessRequestStatus.NotSet,
        int communityId = 0) : base(id)
    {
        FirstName = firstName;
        MiddleName = middleName;
        LastName = lastName;
        Age = age;
        Address = address;
        Email = email;
        PhoneNumber = phoneNumber;
        _state = DeriveState(status, isVerified);
        _bannedWasVerified = isVerified;
        VerifiedByAdminId = verifiedByAdminId;
        VerificationDate = verificationDate;
        Record = record;
        Identification = identification;
        AccessRequestStatus = accessRequestStatus;
        CommunityId = communityId;
    }

    public string FirstName { get; }
    public string MiddleName { get; }
    public string LastName { get; }
    public int Age { get; }
    public string Address { get; }
    public string Email { get; }

    public string TypedFullName => string.Join(
        ' ',
        new[] { FirstName, MiddleName, LastName }
            .Select(part => part?.Trim() ?? "")
            .Where(part => part.Length > 0));
    public string PhoneNumber { get; }
    private MembershipState _state;
    private bool _bannedWasVerified;

    public MemberStatus Status => _state switch
    {
        MembershipState.Applicant => MemberStatus.Active,
        MembershipState.Verified => MemberStatus.NotSet,
        MembershipState.Active => MemberStatus.Active,
        MembershipState.Suspended => MemberStatus.Suspended,
        _ => MemberStatus.Banned
    };

    public bool IsVerified => _state switch
    {
        MembershipState.Applicant => false,
        MembershipState.Banned => _bannedWasVerified,
        _ => true
    };

    public MemberId? VerifiedByAdminId { get; private set; }
    public DateTime? VerificationDate { get; private set; }
    public MembershipRecord? Record { get; private set; }
    public Identification? Identification { get; private set; }
    public AccessRequestStatus AccessRequestStatus { get; private set; }
    public int CommunityId { get; private set; }

    private static MembershipState DeriveState(MemberStatus status, bool isVerified)
    {
        if (status == MemberStatus.Banned)
            return MembershipState.Banned;
        if (!isVerified)
            return MembershipState.Applicant;
        return status switch
        {
            MemberStatus.Active => MembershipState.Active,
            MemberStatus.Suspended => MembershipState.Suspended,
            MemberStatus.NotSet => MembershipState.Verified,
            _ => MembershipState.Applicant
        };
    }

    public static Result<Member> Create(
        string firstName,
        string middleName,
        string lastName,
        int age,
        string address,
        string email,
        string phoneNumber,
        MemberStatus status,
        MembershipRecord? record = null,
        int communityId = 0)
    {
        var firstNameResult = firstName.Validate(nameof(firstName));
        if (firstNameResult.IsFailure)
            return firstNameResult.Error;

        var lastNameResult = lastName.Validate(nameof(lastName));
        if (lastNameResult.IsFailure)
            return lastNameResult.Error;

        var emailResult = email.Validate(nameof(email));
        if (emailResult.IsFailure)
            return emailResult.Error;

        var phoneResult = phoneNumber.Validate(nameof(phoneNumber));
        if (phoneResult.IsFailure)
            return phoneResult.Error;

        var statusResult = status.ValidateDefined(nameof(status));
        if (statusResult.IsFailure)
            return statusResult.Error;

        var notDefaultResult = status.ValidateNotDefault(nameof(status));
        if (notDefaultResult.IsFailure)
            return notDefaultResult.Error;

        if (status == MemberStatus.Suspended)
            return new ValidationError(nameof(status), "A new member cannot be suspended.");

        return new Member(
            new MemberId(default),
            firstNameResult.Value,
            middleName,
            lastNameResult.Value,
            age,
            address?.Trim() ?? "",
            emailResult.Value,
            phoneResult.Value,
            status,
            false,
            null,
            null,
            record,
            communityId: communityId);
    }

    public static Member Create(
        MemberId id,
        string firstName,
        string middleName,
        string lastName,
        int age,
        string address,
        string email,
        string phoneNumber,
        MemberStatus status,
        bool isVerified,
        MemberId? verifiedByAdminId,
        DateTime? verificationDate,
        MembershipRecord? record = null,
        Identification? identification = null,
        AccessRequestStatus accessRequestStatus = AccessRequestStatus.NotSet,
        int communityId = 0)
    {
        return new Member(
            id,
            firstName,
            middleName,
            lastName,
            age,
            address,
            email,
            phoneNumber,
            status,
            isVerified,
            verifiedByAdminId,
            verificationDate,
            record,
            identification,
            accessRequestStatus,
            communityId);
    }

    public Result RequestAccess(Identification identification)
    {
        if (identification is null)
            return new ValidationError(nameof(identification), "Identification is required.");

        if (_state == MembershipState.Banned)
            return BannedError();
        if (_state != MembershipState.Applicant)
            return new DomainError(nameof(Status), "Only an applicant can request access.");

        if (AccessRequestStatus == AccessRequestStatus.Pending)
            return new DomainError(nameof(AccessRequestStatus), "Access request is already pending.");

        if (AccessRequestStatus == AccessRequestStatus.Approved)
            return new DomainError(nameof(AccessRequestStatus), "Access has already been approved.");

        Identification = identification;
        AccessRequestStatus = AccessRequestStatus.Pending;
        return Result.Success();
    }

    public Result ApproveAccess(MemberId adminId)
    {
        if (_state == MembershipState.Banned)
            return BannedError();

        if (AccessRequestStatus != AccessRequestStatus.Pending)
            return new DomainError(nameof(AccessRequestStatus), "No pending access request to approve.");

        if (adminId is null)
            return new ValidationError(nameof(adminId), "Admin ID is required.");

        var verifyResult = Verify(adminId);
        if (verifyResult.IsFailure)
            return verifyResult;

        var activateResult = Activate();
        if (activateResult.IsFailure)
            return activateResult;

        AccessRequestStatus = AccessRequestStatus.Approved;
        return Result.Success();
    }

    public Result DenyAccess()
    {
        if (_state == MembershipState.Banned)
            return BannedError();

        if (AccessRequestStatus != AccessRequestStatus.Pending)
            return new DomainError(nameof(AccessRequestStatus), "No pending access request to deny.");

        AccessRequestStatus = AccessRequestStatus.Denied;
        return Result.Success();
    }

    public Result Verify(MemberId adminId)
    {
        if (_state == MembershipState.Banned)
            return BannedError();
        if (_state != MembershipState.Applicant)
            return new DomainError(nameof(Status), "Only an applicant can be verified.");
        if (adminId is null)
            return new ValidationError(nameof(adminId), "Admin ID is required.");

        _state = MembershipState.Verified;
        VerifiedByAdminId = adminId;
        VerificationDate = DateTime.UtcNow;
        AddDomainEvent(new MemberVerifiedEvent(Id, adminId, VerificationDate.Value));
        return Result.Success();
    }

    public Result Activate()
    {
        if (_state == MembershipState.Banned)
            return BannedError();
        if (_state != MembershipState.Verified)
            return new DomainError(nameof(Status), "Only a verified member can be activated.");

        _state = MembershipState.Active;
        return Result.Success();
    }

    public Result Suspend()
    {
        if (_state == MembershipState.Banned)
            return BannedError();
        if (_state != MembershipState.Active)
            return new DomainError(nameof(Status), "Only an active member can be suspended.");

        _state = MembershipState.Suspended;
        return Result.Success();
    }

    public Result Ban()
    {
        if (_state == MembershipState.Banned)
            return BannedError();

        _bannedWasVerified = IsVerified;
        _state = MembershipState.Banned;
        return Result.Success();
    }

    public Result Reinstate()
    {
        if (_state == MembershipState.Banned)
            return BannedError();
        if (_state != MembershipState.Suspended)
            return new DomainError(nameof(Status), "Only suspended members can be reinstated.");

        _state = MembershipState.Active;
        return Result.Success();
    }

    private static DomainError BannedError() =>
        new(nameof(Status), "A banned member cannot change state.");

    /// <summary>Maximum fine balance a member may owe and still borrow.</summary>
    public const decimal MaxOutstandingFineBalance = 50m;

    public bool IsEligibleToBorrow()
    {
        return _state == MembershipState.Active;
    }

    public Result EnsureEligibleToBorrow(decimal outstandingFineBalance, int activeOverdueLoanCount)
    {
        if (!IsEligibleToBorrow())
            return new DomainError(nameof(Status), "Member is not eligible to borrow tools.");

        if (outstandingFineBalance > MaxOutstandingFineBalance)
            return new DomainError(
                nameof(outstandingFineBalance),
                $"Member has an outstanding fine balance above {MaxOutstandingFineBalance:F2}.");

        if (activeOverdueLoanCount > 0)
            return new DomainError(
                nameof(activeOverdueLoanCount),
                "Member has overdue loans and cannot borrow another tool.");

        return Result.Success();
    }
}
