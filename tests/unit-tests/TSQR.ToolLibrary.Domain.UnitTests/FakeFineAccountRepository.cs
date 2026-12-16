using TSQR.ToolLibrary.Domain.Aggregates.FineAccountAggregate;
using TSQR.ToolLibrary.Domain.Aggregates.LoanAggregate;
using TSQR.ToolLibrary.Domain.Aggregates.MemberAggregate;

namespace TSQR.ToolLibrary.Domain.UnitTests;

internal sealed class FakeFineAccountRepository(FineAccount? account = null) : IFineAccountRepository
{
    private FineAccount? account = account;

    public List<FineAccount> Added { get; } = [];

    public List<FineAccount> Updated { get; } = [];

    public Task<FineAccount?> GetByIdAsync(FineAccountId id, CancellationToken cancellationToken = default) =>
        Task.FromResult(account is not null && account.Id.Equals(id) ? account : null);

    public Task<FineAccount?> GetByMemberAsync(MemberId memberId, CancellationToken cancellationToken = default) =>
        Task.FromResult(account is not null && account.MemberId.Equals(memberId) ? account : null);

    public Task AddAsync(FineAccount entity, CancellationToken cancellationToken = default)
    {
        Added.Add(entity);
        account = entity;
        return Task.CompletedTask;
    }

    public void Update(FineAccount entity) => Updated.Add(entity);

    public void Delete(FineAccount entity) { }
}
