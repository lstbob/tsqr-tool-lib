namespace TSQR.ToolLibrary.Domain.UnitTests;

public class RabbitMqTransportRegistrationTests
{
    [Fact]
    public void TheRabbitMqTransportIsRegisteredAtStartup()
    {
        var program = File.ReadAllText(WebApiPath("Program.cs"));

        Assert.Contains("AddTsqrRabbitMqTransport", program);
    }

    [Fact]
    public void TheLoggingPlaceholderTransportIsGone()
    {
        var program = File.ReadAllText(WebApiPath("Program.cs"));

        Assert.DoesNotContain("LoggingIntegrationEventTransport", program);
        Assert.False(File.Exists(WebApiPath("Messaging", "LoggingIntegrationEventTransport.cs")));
    }

    [Fact]
    public void TheWebApiProjectReferencesTheRabbitMqPackage()
    {
        var project = File.ReadAllText(WebApiPath("TSQR.ToolLibrary.WebApi.csproj"));

        Assert.Matches(
            "<PackageReference\\s+Include=\"TSQR\\.Common\\.Messaging\\.RabbitMq\"",
            project);
    }

    private static string WebApiPath(params string[] parts) =>
        Path.Combine([FindRepoRoot(), "src", "TSQR.ToolLibrary.WebApi", .. parts]);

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
