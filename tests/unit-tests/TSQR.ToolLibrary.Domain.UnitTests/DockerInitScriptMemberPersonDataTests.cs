using System.Text.RegularExpressions;

namespace TSQR.ToolLibrary.Domain.UnitTests;

public class DockerInitScriptMemberPersonDataTests
{
    [Theory]
    [InlineData("FirstName", "''")]
    [InlineData("MiddleName", "''")]
    [InlineData("LastName", "''")]
    [InlineData("Address", "''")]
    [InlineData("Age", "0")]
    public void The_docker_init_script_gives_the_old_columns_defaults_that_can_run_more_than_once(string column, string value)
    {
        var script = Script();

        Assert.Matches(
            $@"(?is)ALTER\s+TABLE\s+(IF\s+EXISTS\s+)?Members\b.*?ALTER\s+COLUMN\s+{column}\s+SET\s+DEFAULT\s+{Regex.Escape(value)}",
            script);
    }

    [Fact]
    public void The_create_table_statement_still_runs_only_when_the_table_is_missing()
    {
        Assert.Matches(@"(?i)CREATE\s+TABLE\s+IF\s+NOT\s+EXISTS\s+Members\s*\(", Script());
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
