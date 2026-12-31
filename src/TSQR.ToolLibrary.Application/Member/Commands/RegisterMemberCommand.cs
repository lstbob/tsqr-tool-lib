using TSQR.Common.Extensions;
using TSQR.ToolLibrary.Application.Member.Names;
using MemberAgg = TSQR.ToolLibrary.Domain.Aggregates.MemberAggregate.Member;

namespace TSQR.ToolLibrary.Application.Member.Commands;

public record RegisterMemberCommand(
    string FirstName,
    string MiddleName,
    string LastName,
    string Email,
    string PhoneNumber,
    MemberStatus Status,
    MembershipRecord? Record = null)
{
    public RegisterMemberCommand(
        string email,
        string phoneNumber,
        MemberStatus status,
        MembershipRecord? record = null)
        : this("", "", "", email, phoneNumber, status, record)
    {
    }
}

public class RegisterMemberCommandHandler(
    IRepository<MemberAgg, MemberId> memberRepository,
    ICurrentCommunity currentCommunity,
    DomainEventOrchestrator orchestrator,
    IMemberNameWriter memberNameWriter)
    : IInteractor<RegisterMemberCommand, Result<MemberId>>
{
    public async Task<Result<MemberId>> ExecuteAsync(RegisterMemberCommand command, CancellationToken cancellationToken)
    {
        var firstNameResult = command.FirstName.Validate(nameof(command.FirstName));
        if (firstNameResult.IsFailure)
            return firstNameResult.Error;

        var lastNameResult = command.LastName.Validate(nameof(command.LastName));
        if (lastNameResult.IsFailure)
            return lastNameResult.Error;

        var memberResult = MemberAgg.Create(
            command.Email,
            command.PhoneNumber,
            command.Status,
            command.Record,
            currentCommunity.CommunityId.Value);

        if (memberResult.IsFailure)
            return memberResult.Error;

        var member = memberResult.Value;
        await memberRepository.AddAsync(member, cancellationToken);
        await memberNameWriter.SaveTypedNameAsync(
            member.Id,
            string.Join(
                ' ',
                new[] { firstNameResult.Value, command.MiddleName, lastNameResult.Value }
                    .Select(part => part?.Trim() ?? "")
                    .Where(part => part.Length > 0)),
            cancellationToken);
        await orchestrator.SaveEntitiesAsync(member, cancellationToken);

        return member.Id;
    }
}
