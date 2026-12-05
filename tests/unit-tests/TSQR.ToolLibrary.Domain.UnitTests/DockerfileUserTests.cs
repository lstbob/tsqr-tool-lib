namespace TSQR.ToolLibrary.Domain.UnitTests;

public class DockerfileUserTests
{
    [Fact]
    public void RuntimeStageSetsBuiltInAppUserBeforeEntrypoint()
    {
        var runtime = ReadStage("runtime");

        var aptIndex = runtime.FindIndex(line => line.StartsWith("RUN apt-get", StringComparison.Ordinal));
        var userIndex = runtime.FindIndex(line => line == "USER $APP_UID");
        var entrypointIndex = runtime.FindIndex(line => line.StartsWith("ENTRYPOINT", StringComparison.Ordinal));

        Assert.True(aptIndex >= 0, "The runtime stage has no `RUN apt-get` line.");
        Assert.True(userIndex >= 0, "The runtime stage has no `USER $APP_UID` line.");
        Assert.True(entrypointIndex >= 0, "The runtime stage has no `ENTRYPOINT` line.");
        Assert.True(userIndex > aptIndex, "The `USER $APP_UID` line must come after the `RUN apt-get` line.");
        Assert.True(userIndex < entrypointIndex, "The `USER $APP_UID` line must come before the `ENTRYPOINT` line.");
    }

    [Fact]
    public void RuntimeStageDoesNotSetUserToRoot()
    {
        var rootUserLines = ReadStage("runtime")
            .Where(IsUserLine)
            .Where(line => IsRootUser(line["USER ".Length..]))
            .ToList();

        Assert.Empty(rootUserLines);
    }

    [Fact]
    public void BuildStageHasNoUserInstruction()
    {
        var userLines = ReadStage("build").Where(IsUserLine).ToList();

        Assert.Empty(userLines);
    }

    private static List<string> ReadStage(string stageName)
    {
        var lines = File.ReadAllLines(Path.Combine(FindRepoRoot(), "Dockerfile"))
            .Select(line => line.Trim())
            .ToList();

        var start = lines.FindIndex(line => IsFromLine(line)
            && line.EndsWith($" AS {stageName}", StringComparison.OrdinalIgnoreCase));
        Assert.True(start >= 0, $"The Dockerfile has no `FROM ... AS {stageName}` line.");

        var nextFrom = lines.FindIndex(start + 1, IsFromLine);
        var end = nextFrom < 0 ? lines.Count : nextFrom;

        return lines.GetRange(start + 1, end - start - 1);
    }

    private static bool IsFromLine(string line) =>
        line.StartsWith("FROM ", StringComparison.OrdinalIgnoreCase);

    private static bool IsUserLine(string line) =>
        line.StartsWith("USER ", StringComparison.OrdinalIgnoreCase);

    private static bool IsRootUser(string argument)
    {
        var user = argument.Trim().Split(':')[0];
        return user.Equals("root", StringComparison.OrdinalIgnoreCase) || user == "0";
    }

    private static string FindRepoRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Dockerfile")))
        {
            directory = directory.Parent;
        }

        Assert.NotNull(directory);
        return directory.FullName;
    }
}
