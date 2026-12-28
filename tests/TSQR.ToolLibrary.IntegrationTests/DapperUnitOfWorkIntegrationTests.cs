using Npgsql;
using TSQR.ToolLibrary.Infrastructure.Persistence.Relational.Dapper;
using TSQR.ToolLibrary.Infrastructure.Persistence.Relational.Postgres;
using TSQR.ToolLibrary.IntegrationTests.Support;

namespace TSQR.ToolLibrary.IntegrationTests;

[Collection(IntegrationCollection.Name)]
public sealed class DapperUnitOfWorkIntegrationTests(ToolLibraryApiFixture fixture) : ApiTestBase(fixture)
{
    [Fact]
    public async Task A_failed_commit_stores_no_row()
    {
        var connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__DefaultConnection")!;
        var name = $"UoW-{Guid.NewGuid():N}";
        using var uow = new DapperUnitOfWork(new PostgresConnectionFactory(connectionString));

        await uow.Connection.ExecuteAsync(
            "INSERT INTO Manufacturers (Name) VALUES (@name)",
            new { name });

        var pid = await uow.Connection.ExecuteScalarAsync<int>("SELECT pg_backend_pid()");
        await Database.ExecuteAsync("SELECT pg_terminate_backend(@pid)", ("pid", pid));

        await Assert.ThrowsAnyAsync<Exception>(() => uow.SaveChangesAsync());

        var stored = await Database.ScalarAsync<long>(
            "SELECT count(*) FROM Manufacturers WHERE Name = @name",
            ("name", name));
        Assert.Equal(0, stored);
    }
}
