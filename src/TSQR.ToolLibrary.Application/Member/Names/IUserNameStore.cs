namespace TSQR.ToolLibrary.Application.Member.Names;

public interface IUserNameStore
{
    Task AddIfAbsentAsync(Guid userId, string fullName, CancellationToken cancellationToken = default);

    Task UpsertIfNewerAsync(Guid userId, string fullName, int nameVersion, CancellationToken cancellationToken = default);
}
