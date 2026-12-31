namespace TSQR.ToolLibrary.IntegrationTests.Support;

internal static class InitScripts
{
    private const string InfraDirVariable = "TSQR_DEPLOY_INFRA_DIR";
    private const string SolutionFile = "TSQR.ToolLibrary.sln";

    public static IReadOnlyList<string> Find()
    {
        var directory = FindInfraDirectory();

        return Directory
            .GetFiles(directory, "*-tool-library*.sql")
            .OrderBy(Path.GetFileName, StringComparer.Ordinal)
            .ToList();
    }

    public static IReadOnlyList<string> FindMigrations()
    {
        var directory = Path.GetFullPath(Path.Combine(FindInfraDirectory(), "..", "migrations", "tsqr_tool_library"));
        if (!Directory.Exists(directory))
            return [];

        var baseline = Path.Combine(directory, "baseline.txt");
        var applied = File.Exists(baseline)
            ? File.ReadAllLines(baseline).Select(line => line.Trim()).Where(line => line.Length > 0).ToHashSet(StringComparer.Ordinal)
            : [];

        return Directory
            .GetFiles(directory, "*.sql")
            .Where(path => System.Text.RegularExpressions.Regex.IsMatch(Path.GetFileName(path), "^[0-9]{4}_.*\\.sql$"))
            .Where(path => !applied.Contains(Path.GetFileName(path)))
            .OrderBy(Path.GetFileName, StringComparer.Ordinal)
            .ToList();
    }

    private static string FindInfraDirectory()
    {
        var fromEnvironment = Environment.GetEnvironmentVariable(InfraDirVariable);
        if (!string.IsNullOrWhiteSpace(fromEnvironment) && Directory.Exists(fromEnvironment))
            return fromEnvironment;

        var repositoryRoot = FindRepositoryRoot();
        var sibling = repositoryRoot is null
            ? null
            : Path.GetFullPath(Path.Combine(repositoryRoot, "..", "tsqr-deploy", "infra"));
        if (sibling is not null && Directory.Exists(sibling))
            return sibling;

        throw new DirectoryNotFoundException(
            $"The tool-library init scripts were not found. Set {InfraDirVariable} "
            + $"(current value: '{fromEnvironment}') or put the folder 'tsqr-deploy/infra' "
            + $"next to the repository (looked in: '{sibling}').");
    }

    private static string? FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, SolutionFile)))
                return directory.FullName;

            directory = directory.Parent;
        }

        return null;
    }
}
