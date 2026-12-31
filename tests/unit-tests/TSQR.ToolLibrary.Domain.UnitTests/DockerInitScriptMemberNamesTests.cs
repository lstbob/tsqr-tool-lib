using System.Text.RegularExpressions;

namespace TSQR.ToolLibrary.Domain.UnitTests;

public class DockerInitScriptMemberNamesTests
{
    [Theory]
    [InlineData("MemberAccounts")]
    [InlineData("UserNames")]
    [InlineData("MemberNames")]
    [InlineData("processed_integration_events")]
    public void TheDockerInitScriptCreatesTheTableIdempotently(string table) =>
        Assert.Matches($@"(?i)CREATE\s+TABLE\s+IF\s+NOT\s+EXISTS\s+{table}\s*\(", Script());

    [Fact]
    public void TheDockerInitScriptCreatesTheDisplayNameViewWithCreateOrReplace()
    {
        var script = Script();

        Assert.Matches(@"(?i)CREATE\s+OR\s+REPLACE\s+VIEW\s+MemberDisplayNames", script);
        Assert.Contains("UserNames", script);
        Assert.Contains("MemberNames", script);
    }

    private static string Script()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Dockerfile")))
            directory = directory.Parent;

        Assert.NotNull(directory);
        return File.ReadAllText(Path.Combine(directory.FullName, "src", "TSQR.ToolLibrary.WebApi", "docker", "init.sql"));
    }
}
