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
