using Testcontainers.PostgreSql;

namespace TSQR.ToolLibrary.IntegrationTests.Support;

public sealed class ToolLibraryApiFixture : IAsyncLifetime
{
    private const string ConnectionVariable = "ConnectionStrings__DefaultConnection";
    private const string PublicKeyVariable = "Jwt__PublicKeyBase64";

    private PostgreSqlContainer? _container;

    internal ToolLibraryApiFactory Factory { get; private set; } = null!;

    internal TestDatabase Database { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        _container = new PostgreSqlBuilder("postgres:16")
            .WithDatabase("tsqr_tool_library")
            .Build();

        try
        {
            await _container.StartAsync();
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException(
                "The PostgreSQL container did not start. Docker must run for the integration tests.",
                ex);
        }

        foreach (var script in InitScripts.Find())
            await RunScriptAsync(script);

        await _container.ExecScriptAsync(
            "CREATE TABLE IF NOT EXISTS \"_SchemaVersions\" (schemaversionsid SERIAL PRIMARY KEY, "
            + "scriptname VARCHAR(255) NOT NULL UNIQUE, applied TIMESTAMP NOT NULL DEFAULT now());");

        foreach (var migration in InitScripts.FindMigrations())
            await RunScriptAsync(migration);

        var connectionString = _container.GetConnectionString();
        Database = new TestDatabase(connectionString);
        await EnsureSeedRowsAsync();

        Environment.SetEnvironmentVariable(ConnectionVariable, connectionString);
        Environment.SetEnvironmentVariable(PublicKeyVariable, TestTokens.PublicKeyBase64);

        Factory = new ToolLibraryApiFactory();
        _ = Factory.Server;
    }

    public async Task DisposeAsync()
    {
        if (Factory is not null)
            await Factory.DisposeAsync();

        Environment.SetEnvironmentVariable(ConnectionVariable, null);
        Environment.SetEnvironmentVariable(PublicKeyVariable, null);

        if (_container is not null)
            await _container.DisposeAsync();
    }

    private async Task RunScriptAsync(string path)
    {
        var script = "\\set ON_ERROR_STOP on\n" + await File.ReadAllTextAsync(path);
        var result = await _container!.ExecScriptAsync(script);

        if (result.ExitCode != 0)
            throw new InvalidOperationException(
                $"Init script '{Path.GetFileName(path)}' failed with exit code {result.ExitCode}: {result.Stderr}");
    }

    private async Task EnsureSeedRowsAsync()
    {
        var member = await Database.ScalarAsync<long>("SELECT count(*) FROM Members WHERE Id = 1");
        var manufacturer = await Database.ScalarAsync<long>("SELECT count(*) FROM Manufacturers WHERE Id = 1");

        if (member != 1 || manufacturer != 1)
            throw new InvalidOperationException(
                "The seed rows member 1 and manufacturer 1 are missing. Check 02-tool-library.sql.");
    }
}
