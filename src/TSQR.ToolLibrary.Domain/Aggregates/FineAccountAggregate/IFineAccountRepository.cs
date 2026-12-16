namespace TSQR.ToolLibrary.Domain.Aggregates.FineAccountAggregate;

public interface IFineAccountRepository : IRepository<FineAccount, FineAccountId>
{
    Task<FineAccount?> GetByMemberAsync(MemberId memberId, CancellationToken cancellationToken = default);
}
