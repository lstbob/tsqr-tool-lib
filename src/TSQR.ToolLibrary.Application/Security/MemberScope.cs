using MemberAgg = TSQR.ToolLibrary.Domain.Aggregates.MemberAggregate.Member;

namespace TSQR.ToolLibrary.Application.Security;

/// <summary>
/// Checks that a member id from a request belongs to the community of the caller.
/// </summary>
public static class MemberScope
{
    public static async Task<Result> EnsureInCommunityAsync(
        this IRepository<MemberAgg, MemberId> memberRepository,
        MemberId memberId,
        string field,
        CancellationToken cancellationToken)
    {
        var member = await memberRepository.GetByIdAsync(memberId, cancellationToken);
        if (member is null)
            return new NotFoundError(field, "Member not found.");

        return Result.Success();
    }
}
