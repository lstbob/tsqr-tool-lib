namespace TSQR.ToolLibrary.Application.Member.Names;

public interface IMemberNameWriter
{
    Task SaveTypedNameAsync(MemberId memberId, string fullName, CancellationToken cancellationToken = default);
}
