using TSQR.ToolLibrary.Application.Member.Names;
using MemberAgg = TSQR.ToolLibrary.Domain.Aggregates.MemberAggregate.Member;

namespace TSQR.ToolLibrary.Application.Member.Commands;

public record RegisterMemberCommand(
    string FirstName,
    string MiddleName,
    string LastName,
    int Age,
    string Address,
    string Email,
    string PhoneNumber,
    MemberStatus Status,
    MembershipRecord? Record = null);

public class RegisterMemberCommandHandler(
    IRepository<MemberAgg, MemberId> memberRepository,
    ICurrentCommunity currentCommunity,
    DomainEventOrchestrator orchestrator,
    IMemberNameWriter? memberNameWriter = null)
    : IInteractor<RegisterMemberCommand, Result<MemberId>>
{
    public async Task<Result<MemberId>> ExecuteAsync(RegisterMemberCommand command, CancellationToken cancellationToken)
    {
        var memberResult = MemberAgg.Create(
            command.FirstName,
            command.MiddleName,
            command.LastName,
            command.Age,
            command.Address,
            command.Email,
            command.PhoneNumber,
            command.Status,
            command.Record,
            currentCommunity.CommunityId.Value);

        if (memberResult.IsFailure)
            return memberResult.Error;

        var member = memberResult.Value;
        await memberRepository.AddAsync(member, cancellationToken);
        if (memberNameWriter is not null)
            await memberNameWriter.SaveTypedNameAsync(member.Id, member.TypedFullName, cancellationToken);
        await orchestrator.SaveEntitiesAsync(member, cancellationToken);

        return member.Id;
    }
}
