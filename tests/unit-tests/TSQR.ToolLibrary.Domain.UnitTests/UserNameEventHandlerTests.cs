using TSQR.ToolLibrary.Application.IntegrationEvents.Inbound;
using TSQR.ToolLibrary.Application.Member.Names;

namespace TSQR.ToolLibrary.Domain.UnitTests;

public class UserNameEventHandlerTests
{
    private static readonly Guid UserId = Guid.Parse("11111111-1111-1111-1111-111111111111");

    [Fact]
    public async Task UserRegistered_AddsTheTrimmedNameIfAbsentAndNeverPassesTheEmail()
    {
        var store = new FakeUserNameStore();
        var handler = new UserRegisteredHandler(store);

        await handler.HandleAsync(new UserRegistered(UserId, "ada@example.com", "  Ada Lovelace "), CancellationToken.None);

        var call = Assert.Single(store.Calls);
        Assert.Equal("add", call.Kind);
        Assert.Equal(UserId, call.UserId);
        Assert.Equal("Ada Lovelace", call.FullName);
        Assert.DoesNotContain("ada@example.com", call.ToString());
    }

    [Fact]
    public async Task UserNameChanged_UpsertsTheNameWithItsVersion()
    {
        var store = new FakeUserNameStore();
        var handler = new UserNameChangedHandler(store);

        await handler.HandleAsync(new UserNameChanged(UserId, "Ada King", 2), CancellationToken.None);

        var call = Assert.Single(store.Calls);
        Assert.Equal("upsert", call.Kind);
        Assert.Equal(UserId, call.UserId);
        Assert.Equal("Ada King", call.FullName);
        Assert.Equal(2, call.NameVersion);
    }

    [Fact]
    public async Task AnEventWithAnEmptyUserId_CallsNothing()
    {
        var store = new FakeUserNameStore();

        await new UserRegisteredHandler(store).HandleAsync(new UserRegistered(Guid.Empty, "a@example.com", "Ada"), CancellationToken.None);
        await new UserNameChangedHandler(store).HandleAsync(new UserNameChanged(Guid.Empty, "Ada", 1), CancellationToken.None);

        Assert.Empty(store.Calls);
    }

    private sealed class FakeUserNameStore : IUserNameStore
    {
        public List<Call> Calls { get; } = [];

        public Task AddIfAbsentAsync(Guid userId, string fullName, CancellationToken cancellationToken = default)
        {
            Calls.Add(new Call("add", userId, fullName, 0));
            return Task.CompletedTask;
        }

        public Task UpsertIfNewerAsync(Guid userId, string fullName, int nameVersion, CancellationToken cancellationToken = default)
        {
            Calls.Add(new Call("upsert", userId, fullName, nameVersion));
            return Task.CompletedTask;
        }
    }

    private sealed record Call(string Kind, Guid UserId, string FullName, int NameVersion);
}
