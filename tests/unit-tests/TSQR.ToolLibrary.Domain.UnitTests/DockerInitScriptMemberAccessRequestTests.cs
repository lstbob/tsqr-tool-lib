using System.Text.RegularExpressions;

namespace TSQR.ToolLibrary.Domain.UnitTests;

public class DockerInitScriptMemberAccessRequestTests
{
    [Fact]
    public void DockerInitScriptMatchesTheDeployMigration()
    {
        var root = FindRepoRoot();
        var members = MembersTable(File.ReadAllText(Path.Combine(
            root, "src", "TSQR.ToolLibrary.WebApi", "docker", "init.sql")));
        var migration = File.ReadAllText(Path.Combine(FindInfraDirectory(root), "32-tool-library-member-access-request.sql"));

        Assert.Matches(Column("AccessRequestStatus", @"INTEGER\s+NOT\s+NULL\s+DEFAULT\s+0"), members);
        Assert.Matches(Column("IdentificationType", @"INTEGER"), members);
        Assert.DoesNotMatch(Column("IdentificationType", @"INTEGER\s+NOT\s+NULL"), members);
        Assert.Matches(Column("IdentificationReference", @"VARCHAR\(200\)"), members);
        Assert.DoesNotMatch(Column("IdentificationReference", @"VARCHAR\(200\)\s+NOT\s+NULL"), members);

        Assert.Matches(
            @"CONSTRAINT\s+CK_Members_AccessRequestStatus\s+CHECK\s*\(\s*AccessRequestStatus\s+BETWEEN\s+0\s+AND\s+3\s*\)",
            members);
        Assert.Matches(
            @"CONSTRAINT\s+CK_Members_IdentificationType\s+CHECK\s*\(\s*IdentificationType\s+IS\s+NULL\s+OR\s+IdentificationType\s+BETWEEN\s+0\s+AND\s+2\s*\)",
            members);

        Assert.Contains("AccessRequestStatus INTEGER NOT NULL DEFAULT 0", migration);
        Assert.Contains("IdentificationType INTEGER;", migration);
        Assert.Contains("IdentificationReference VARCHAR(200);", migration);
    }

    private static string Column(string name, string definition) =>
        @"(?im)^\s*" + name + @"\s+" + definition + @"\s*,?\s*$";

    private static string MembersTable(string script)
    {
        var match = Regex.Match(
            script,
            @"CREATE TABLE IF NOT EXISTS Members \((?<body>.*?)\n\);",
            RegexOptions.Singleline);
        Assert.True(match.Success, "init.sql has no Members table definition.");
        return match.Groups["body"].Value;
    }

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
