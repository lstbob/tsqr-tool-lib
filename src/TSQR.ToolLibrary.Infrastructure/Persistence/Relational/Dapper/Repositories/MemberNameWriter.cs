using TSQR.ToolLibrary.Application.Member.Names;
using TSQR.ToolLibrary.Infrastructure.Persistence.Relational.Abstractions;

namespace TSQR.ToolLibrary.Infrastructure.Persistence.Relational.Dapper.Repositories;

public sealed class MemberNameWriter(ISqlUnitOfWork uow) : IMemberNameWriter
{
    public Task SaveTypedNameAsync(MemberId memberId, string fullName, CancellationToken cancellationToken = default) =>
        uow.Connection.ExecuteAsync(
            @"INSERT INTO MemberNames (MemberId, FullName)
              VALUES (@MemberId, @FullName)
              ON CONFLICT (MemberId) DO UPDATE SET FullName = EXCLUDED.FullName",
            new { MemberId = memberId.Value, FullName = fullName });
}
