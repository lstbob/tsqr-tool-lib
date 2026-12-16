using System.Text.RegularExpressions;

namespace TSQR.ToolLibrary.Domain.UnitTests;

public class DockerInitScriptFineLedgerTests
{
    [Theory]
    [InlineData("FineAccounts")]
    [InlineData("FineLedgerEntries")]
    public void The_local_init_script_creates_the_table_like_the_deploy_script(string table)
    {
        var root = FindRepoRoot();
        var local = ReadLocal(root);
        var deploy = ReadDeploy(root);

        var localBody = TableBody(local, table, "init.sql");
        var deployBody = TableBody(deploy, table, "34-tool-library-fine-accounts.sql");

        Assert.Equal(deployBody, localBody);
    }

    [Fact]
    public void The_local_init_script_creates_the_same_indexes_as_the_deploy_script()
    {
        var root = FindRepoRoot();

        var local = Indexes(ReadLocal(root));
        var deploy = Indexes(ReadDeploy(root));

        Assert.Equal(2, deploy.Count);
        Assert.Equal(deploy, local);
        Assert.Contains(local, i => i.Contains("UX_FineLedgerEntries_AccruedLoan", StringComparison.Ordinal)
            && i.Contains("WHERE Kind = 1", StringComparison.Ordinal));
    }

    [Fact]
    public void The_local_init_script_lists_the_ledger_constraints()
    {
        var local = TableBody(ReadLocal(FindRepoRoot()), "FineLedgerEntries", "init.sql");

        Assert.Contains("CONSTRAINT CK_FineLedgerEntries_Kind CHECK (Kind BETWEEN 1 AND 3)", local);
        Assert.Contains("CONSTRAINT CK_FineLedgerEntries_Amount CHECK (Amount > 0)", local);
        Assert.Contains("REFERENCES FineAccounts(Id)", local);
    }

    private static string ReadLocal(string root) =>
        File.ReadAllText(Path.Combine(root, "src", "TSQR.ToolLibrary.WebApi", "docker", "init.sql"));

    private static string ReadDeploy(string root) =>
        File.ReadAllText(Path.Combine(FindInfraDirectory(root), "34-tool-library-fine-accounts.sql"));

    private static string Normalize(string text) => Regex.Replace(text, @"\s+", " ").Trim();

    private static string TableBody(string script, string table, string source)
    {
        var match = Regex.Match(
            script,
            @"CREATE TABLE IF NOT EXISTS " + table + @"\s*\((?<body>.*?)\n\);",
            RegexOptions.Singleline | RegexOptions.IgnoreCase);
        Assert.True(match.Success, $"{source} has no {table} table definition.");
        return Normalize(match.Groups["body"].Value);
    }

    private static List<string> Indexes(string script) =>
        Regex.Matches(
                script,
                @"CREATE (UNIQUE )?INDEX IF NOT EXISTS (UX|IX)_FineLedgerEntries\w*.*?;",
                RegexOptions.Singleline | RegexOptions.IgnoreCase)
            .Select(m => Normalize(m.Value))
            .Order(StringComparer.Ordinal)
            .ToList();

    private static string FindInfraDirectory(string root)
    {
        var fromEnvironment = Environment.GetEnvironmentVariable("TSQR_DEPLOY_INFRA_DIR");
        if (!string.IsNullOrWhiteSpace(fromEnvironment) && Directory.Exists(fromEnvironment))
            return fromEnvironment;

        var sibling = Path.GetFullPath(Path.Combine(root, "..", "tsqr-deploy", "infra"));
        Assert.True(Directory.Exists(sibling), $"The deploy infra folder was not found at '{sibling}'.");
        return sibling;
    }

    private static string FindRepoRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Dockerfile")))
            directory = directory.Parent;

        Assert.NotNull(directory);
        return directory.FullName;
    }
}
