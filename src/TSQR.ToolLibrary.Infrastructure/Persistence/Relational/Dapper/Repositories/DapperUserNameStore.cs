using TSQR.ToolLibrary.Application.Member.Names;
using TSQR.ToolLibrary.Infrastructure.Persistence.Relational.Abstractions;

namespace TSQR.ToolLibrary.Infrastructure.Persistence.Relational.Dapper.Repositories;

public sealed class DapperUserNameStore(ISqlUnitOfWork uow) : IUserNameStore
{
    public Task AddIfAbsentAsync(Guid userId, string fullName, CancellationToken cancellationToken = default) =>
        uow.Connection.ExecuteAsync(
            @"INSERT INTO UserNames (UserId, FullName, NameVersion)
              VALUES (@UserId, @FullName, 0)
              ON CONFLICT (UserId) DO NOTHING",
            new { UserId = userId, FullName = fullName });

    public Task UpsertIfNewerAsync(Guid userId, string fullName, int nameVersion, CancellationToken cancellationToken = default) =>
        uow.Connection.ExecuteAsync(
            @"INSERT INTO UserNames (UserId, FullName, NameVersion)
              VALUES (@UserId, @FullName, @NameVersion)
              ON CONFLICT (UserId) DO UPDATE
              SET FullName = EXCLUDED.FullName, NameVersion = EXCLUDED.NameVersion
              WHERE UserNames.NameVersion < EXCLUDED.NameVersion",
            new { UserId = userId, FullName = fullName, NameVersion = nameVersion });
}
