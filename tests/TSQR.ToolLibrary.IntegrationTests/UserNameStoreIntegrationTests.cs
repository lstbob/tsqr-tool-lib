using TSQR.ToolLibrary.Application.IntegrationEvents.Inbound;
using TSQR.ToolLibrary.Application.Member.Names;
using TSQR.ToolLibrary.Infrastructure.Persistence.Relational.Dapper;
using TSQR.ToolLibrary.Infrastructure.Persistence.Relational.Dapper.Repositories;
using TSQR.ToolLibrary.Infrastructure.Persistence.Relational.Postgres;
using TSQR.ToolLibrary.IntegrationTests.Support;

namespace TSQR.ToolLibrary.IntegrationTests;

[Collection(IntegrationCollection.Name)]
public sealed class UserNameStoreIntegrationTests(ToolLibraryApiFixture fixture) : ApiTestBase(fixture)
{
    [Fact]
    public async Task A_registered_user_gets_a_name_copy()
    {
        var user = Guid.NewGuid();

        await Handle(new UserRegistered(user, "ada@example.test", "  Ada Lovelace "));

        Assert.Equal(("Ada Lovelace", 0), await Stored(user));
        Assert.Equal(0, await Database.ScalarAsync<long>(
            "SELECT count(*) FROM UserNames WHERE position('@' in FullName) > 0 AND UserId = @id", ("id", user)));
    }

    [Fact]
    public async Task A_late_registration_does_not_overwrite_a_newer_name()
    {
        var user = Guid.NewGuid();
        await Handle(new UserNameChanged(user, "Ada King", 3));

        await Handle(new UserRegistered(user, "ada@example.test", "Ada Lovelace"));

        Assert.Equal(("Ada King", 3), await Stored(user));
    }

    [Fact]
    public async Task A_name_change_for_an_unknown_user_adds_the_name_copy()
    {
        var user = Guid.NewGuid();

        await Handle(new UserNameChanged(user, "Grace Hopper", 2));

        Assert.Equal(("Grace Hopper", 2), await Stored(user));
    }

    [Fact]
    public async Task A_newer_name_change_replaces_the_name_and_version()
    {
        var user = Guid.NewGuid();
        await Handle(new UserNameChanged(user, "Ada Lovelace", 1));

        await Handle(new UserNameChanged(user, "Ada King", 2));

        Assert.Equal(("Ada King", 2), await Stored(user));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public async Task An_older_or_equal_name_change_changes_nothing(int version)
    {
        var user = Guid.NewGuid();
        await Handle(new UserNameChanged(user, "Ada King", 2));

        await Handle(new UserNameChanged(user, "Ada Byron", version));

        Assert.Equal(("Ada King", 2), await Stored(user));
    }

    private async Task Handle(UserRegistered message)
    {
        using var uow = new DapperUnitOfWork(new PostgresConnectionFactory(ConnectionString));
        await new UserRegisteredHandler(new DapperUserNameStore(uow)).HandleAsync(message, CancellationToken.None);
        await uow.SaveChangesAsync();
    }

    private async Task Handle(UserNameChanged message)
    {
        using var uow = new DapperUnitOfWork(new PostgresConnectionFactory(ConnectionString));
        await new UserNameChangedHandler(new DapperUserNameStore(uow)).HandleAsync(message, CancellationToken.None);
        await uow.SaveChangesAsync();
    }

    private async Task<(string FullName, int NameVersion)> Stored(Guid user) =>
        (await Database.ScalarAsync<string>("SELECT FullName FROM UserNames WHERE UserId = @id", ("id", user)) ?? "<none>",
         await Database.ScalarAsync<int>("SELECT NameVersion FROM UserNames WHERE UserId = @id", ("id", user)));

    internal static string ConnectionString =>
        Environment.GetEnvironmentVariable("ConnectionStrings__DefaultConnection")!;
}
