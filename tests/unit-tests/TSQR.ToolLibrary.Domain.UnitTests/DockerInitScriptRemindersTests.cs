namespace TSQR.ToolLibrary.Domain.UnitTests;

public class DockerInitScriptRemindersTests
{
    private const string PickupColumn =
        "ALTER TABLE Reservations ADD COLUMN IF NOT EXISTS PickupReminderSentAt TIMESTAMP NULL;";

    private const string ReturnColumn =
        "ALTER TABLE Loans ADD COLUMN IF NOT EXISTS ReturnReminderSentAt TIMESTAMP NULL;";

    [Fact]
    public void The_local_init_script_adds_the_reminder_columns_like_the_deploy_migration()
    {
        var root = FindRepoRoot();
        var init = File.ReadAllText(Path.Combine(root, "src", "TSQR.ToolLibrary.WebApi", "docker", "init.sql"));
        var migration = File.ReadAllText(Path.Combine(FindInfraDirectory(root), "36-tool-library-reminders.sql"));

        Assert.Contains(PickupColumn, migration);
        Assert.Contains(ReturnColumn, migration);
        Assert.Contains(PickupColumn, init);
        Assert.Contains(ReturnColumn, init);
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
