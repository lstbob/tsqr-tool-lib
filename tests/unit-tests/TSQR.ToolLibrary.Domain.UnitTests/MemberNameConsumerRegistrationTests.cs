using System.Text.Json;
using System.Text.RegularExpressions;

namespace TSQR.ToolLibrary.Domain.UnitTests;

public class MemberNameConsumerRegistrationTests
{
    [Fact]
    public void TheConsumerAndTheNameHandlersAreRegisteredInsideTheRabbitMqHostGuard()
    {
        var program = File.ReadAllText(WebApiPath("Program.cs"));
        var guard = program.IndexOf("RabbitMq:Host", StringComparison.Ordinal);
        var block = Block(program, guard);

        Assert.Contains("AddTsqrIntegrationEventConsumer", block);
        Assert.Matches(@"AddIntegrationEventHandler<\s*UserRegistered\s*,\s*UserRegisteredHandler\s*>", block);
        Assert.Matches(@"AddIntegrationEventHandler<\s*UserNameChanged\s*,\s*UserNameChangedHandler\s*>", block);
        Assert.Equal(1, Regex.Matches(program, "AddTsqrIntegrationEventConsumer").Count);
    }

    [Fact]
    public void TheInboxStoreAndInboxUnitOfWorkAreRegistered()
    {
        var program = File.ReadAllText(WebApiPath("Program.cs"));

        Assert.Matches(@"AddScoped<\s*IInboxStore\s*,", program);
        Assert.Matches(@"AddScoped<\s*IInboxUnitOfWork\s*,", program);
        Assert.Matches(@"AddScoped<\s*IUserNameStore\s*,", program);
    }

    [Fact]
    public void TheConsumerServiceNameIsToolLib()
    {
        using var settings = JsonDocument.Parse(File.ReadAllText(WebApiPath("appsettings.json")));

        var name = settings.RootElement.GetProperty("RabbitMq").GetProperty("Consumer").GetProperty("ServiceName").GetString();

        Assert.Equal("tsqr-tool-lib", name);
    }

    [Fact]
    public void WithoutARabbitMqHostNoConsumerIsRegistered()
    {
        var program = File.ReadAllText(WebApiPath("Program.cs"));
        var guard = program.IndexOf("RabbitMq:Host", StringComparison.Ordinal);
        var outside = program.Remove(guard, Block(program, guard).Length);

        Assert.DoesNotContain("AddTsqrIntegrationEventConsumer", outside);
        Assert.DoesNotContain("AddIntegrationEventHandler", outside);
    }

    private static string Block(string program, int guard)
    {
        var open = program.IndexOf('{', guard);
        var depth = 0;
        for (var i = open; i < program.Length; i++)
        {
            if (program[i] == '{') depth++;
            if (program[i] == '}' && --depth == 0)
                return program[open..(i + 1)];
        }

        throw new InvalidOperationException("The RabbitMq:Host guard has no block.");
    }

    private static string WebApiPath(string file)
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Dockerfile")))
            directory = directory.Parent;

        Assert.NotNull(directory);
        return Path.Combine(directory.FullName, "src", "TSQR.ToolLibrary.WebApi", file);
    }
}
