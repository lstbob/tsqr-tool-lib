using TSQR.ToolLibrary.Infrastructure.Persistence.Relational.Abstractions;

namespace TSQR.ToolLibrary.Infrastructure.Persistence.Relational.Dapper.Mappings;

internal sealed record MemberRow
{
    public MemberId Id { get; init; } = null!;
    public string Email { get; init; } = null!;
    public string PhoneNumber { get; init; } = null!;
    public MemberStatus Status { get; init; }
    public bool IsVerified { get; init; }
    public MemberId? VerifiedByAdminId { get; init; }
    public DateTime? VerificationDate { get; init; }
    public MembershipType? MembershipType { get; init; }
    public DateTime? StartDate { get; init; }
    public DateTime? EndDate { get; init; }
    public int CommunityId { get; init; }
    public AccessRequestStatus AccessRequestStatus { get; init; }
    public IdentificationType? IdentificationType { get; init; }
    public string? IdentificationReference { get; init; }
    public long RowVersion { get; init; }
}

internal sealed record MemberInsertDto(
    string Email,
    string PhoneNumber,
    MemberStatus Status,
    bool IsVerified,
    int? VerifiedByAdminId,
    DateTime? VerificationDate,
    MembershipType? MembershipType,
    DateTime? StartDate,
    DateTime? EndDate,
    int CommunityId,
    AccessRequestStatus AccessRequestStatus,
    IdentificationType? IdentificationType,
    string? IdentificationReference);

internal sealed record MemberUpdateDto(
    int Id,
    string Email,
    string PhoneNumber,
    MemberStatus Status,
    bool IsVerified,
    int? VerifiedByAdminId,
    DateTime? VerificationDate,
    MembershipType? MembershipType,
    DateTime? StartDate,
    DateTime? EndDate,
    int CommunityId,
    AccessRequestStatus AccessRequestStatus,
    IdentificationType? IdentificationType,
    string? IdentificationReference,
    long RowVersion);

public sealed class MemberMapping : ISqlEntityMapping<Member, MemberId>
{
    public string TableName => "Members";

    public string InsertSql =>
        @"INSERT INTO Members (Email, PhoneNumber,
                Status, IsVerified, VerifiedByAdminId, VerificationDate,
                MembershipType, StartDate, EndDate, CommunityId,
                AccessRequestStatus, IdentificationType, IdentificationReference)
          VALUES (@Email, @PhoneNumber,
                @Status, @IsVerified, @VerifiedByAdminId, @VerificationDate,
                @MembershipType, @StartDate, @EndDate, @CommunityId,
                @AccessRequestStatus, @IdentificationType, @IdentificationReference)
";

    public string UpdateSql =>
        @"UPDATE Members
          SET Email = @Email, PhoneNumber = @PhoneNumber,
              Status = @Status, IsVerified = @IsVerified,
              VerifiedByAdminId = @VerifiedByAdminId, VerificationDate = @VerificationDate,
              MembershipType = @MembershipType, StartDate = @StartDate, EndDate = @EndDate,
              AccessRequestStatus = @AccessRequestStatus,
              IdentificationType = @IdentificationType,
              IdentificationReference = @IdentificationReference
          WHERE Id = @Id AND CommunityId = @CommunityId AND xmin::text::bigint = @RowVersion
          RETURNING xmin::text::bigint";

    public string DeleteSql =>
        "DELETE FROM Members WHERE Id = @Id AND CommunityId = @CommunityId AND xmin::text::bigint = @RowVersion";

    public async Task<Member?> GetByIdAsync(ISqlConnection db, MemberId id, int communityId)
    {
        var row = await db.QuerySingleOrDefaultAsync<MemberRow>(
            @"SELECT Id, Email, PhoneNumber,
                     Status, IsVerified, VerifiedByAdminId, VerificationDate,
                     MembershipType, StartDate, EndDate, CommunityId,
                     AccessRequestStatus, IdentificationType, IdentificationReference,
                     xmin::text::bigint AS RowVersion
              FROM Members WHERE Id = @Id AND CommunityId = @CommunityId", new { Id = id.Value, CommunityId = communityId });

        if (row is null)
            return null;

        MembershipRecord? record = row.MembershipType.HasValue
            ? MembershipRecord.Create(row.StartDate!.Value, row.MembershipType.Value)
            : null;

        Identification? identification = row.IdentificationType.HasValue && row.IdentificationReference is not null
            && Identification.Create(row.IdentificationType.Value, row.IdentificationReference) is { IsSuccess: true } created
                ? created.Value
                : null;

        var member = Member.Create(
            row.Id,
            row.Email,
            row.PhoneNumber,
            row.Status,
            row.IsVerified,
            row.VerifiedByAdminId,
            row.VerificationDate,
            record,
            identification,
            row.AccessRequestStatus,
            communityId: row.CommunityId);

        member.SetRowVersion(row.RowVersion);
        return member;
    }

    public Task<long> GetRowVersionAsync(ISqlConnection db, MemberId id) =>
        db.ExecuteScalarAsync<long>(
            "SELECT xmin::text::bigint FROM Members WHERE Id = @Id",
            new { Id = id.Value });

    public object ToInsertParameters(Member entity) => new MemberInsertDto(
        entity.Email.Value,
        entity.PhoneNumber.Value,
        entity.Status,
        entity.IsVerified,
        entity.VerifiedByAdminId?.Value,
        entity.VerificationDate,
        entity.Record?.MembershipType,
        entity.Record?.StartDate,
        entity.Record?.EndDate,
        entity.CommunityId,
        entity.AccessRequestStatus,
        entity.Identification?.Type,
        entity.Identification?.Reference);

    public object ToUpdateParameters(Member entity) => new MemberUpdateDto(
        entity.Id.Value,
        entity.Email.Value,
        entity.PhoneNumber.Value,
        entity.Status,
        entity.IsVerified,
        entity.VerifiedByAdminId?.Value,
        entity.VerificationDate,
        entity.Record?.MembershipType,
        entity.Record?.StartDate,
        entity.Record?.EndDate,
        entity.CommunityId,
        entity.AccessRequestStatus,
        entity.Identification?.Type,
        entity.Identification?.Reference,
        entity.RowVersion);

    public object ToDeleteParameters(Member entity) =>
        new { Id = entity.Id.Value, CommunityId = entity.CommunityId, RowVersion = entity.RowVersion };

    public MemberId CreateId(object databaseId) => new(Convert.ToInt32(databaseId));
}
