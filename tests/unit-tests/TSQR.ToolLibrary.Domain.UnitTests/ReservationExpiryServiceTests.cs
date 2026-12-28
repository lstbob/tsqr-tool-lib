using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using TSQR.ToolLibrary.Application.Reservation.Expiry;
using TSQR.ToolLibrary.WebApi.Scheduling;

namespace TSQR.ToolLibrary.Domain.UnitTests;

public class ReservationExpiryServiceTests
{
    [Fact]
    public async Task Runs_process_manager_once_per_interval_on_fake_time_provider()
    {
        var run = new RunCounter();
        var time = new TimerSignalTimeProvider();
        using var service = Create(run, time, TimeSpan.FromMinutes(5), new RecordingLogger<ReservationExpiryService>());
        await service.StartAsync(CancellationToken.None);
        await time.TimerCreated.WaitAsync(TimeSpan.FromSeconds(30));

        time.Advance(TimeSpan.FromMinutes(5));
        await run.WaitForAsync(1);
        Assert.Equal(1, run.Count);

        time.Advance(TimeSpan.FromMinutes(4));
        await Task.Delay(300);
        Assert.Equal(1, run.Count);

        await service.StopAsync(CancellationToken.None);
    }

    [Fact]
    public async Task Keeps_ticking_after_a_run_throws()
    {
        var run = new RunCounter { ThrowOnRun = 1 };
        var time = new TimerSignalTimeProvider();
        var logger = new RecordingLogger<ReservationExpiryService>();
        using var service = Create(run, time, TimeSpan.FromMinutes(1), logger);
        await service.StartAsync(CancellationToken.None);
        await time.TimerCreated.WaitAsync(TimeSpan.FromSeconds(30));

        time.Advance(TimeSpan.FromMinutes(1));
        await run.WaitForAsync(1);
        time.Advance(TimeSpan.FromMinutes(1));
        await run.WaitForAsync(2);

        Assert.Equal(2, run.Count);
        Assert.Contains(logger.Entries, e => e.Level >= LogLevel.Error && e.Exception is not null);
        await service.StopAsync(CancellationToken.None);
    }

    [Fact]
    public void Interval_defaults_to_one_minute()
    {
        Assert.Equal(TimeSpan.FromMinutes(1), new ReservationExpiryOptions().Interval);

        var options = new ReservationExpiryOptions();
        new ConfigurationBuilder().Build().GetSection("ReservationExpiry").Bind(options);

        Assert.Equal(TimeSpan.FromMinutes(1), options.Interval);
    }

    [Fact]
    public void The_reminder_lead_time_defaults_to_one_day_and_is_set_in_the_application_settings()
    {
        Assert.Equal(TimeSpan.FromDays(1), new ReservationExpiryOptions().ReminderLeadTime);

        var options = new ReservationExpiryOptions();
        new ConfigurationBuilder().Build().GetSection("ReservationExpiry").Bind(options);
        Assert.Equal(TimeSpan.FromDays(1), options.ReminderLeadTime);

        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Dockerfile")))
            directory = directory.Parent;
        Assert.NotNull(directory);
        var settings = new ConfigurationBuilder()
            .AddJsonFile(Path.Combine(directory.FullName, "src", "TSQR.ToolLibrary.WebApi", "appsettings.json"))
            .Build();
        Assert.Equal("1.00:00:00", settings["ReservationExpiry:ReminderLeadTime"]);
    }

    [Fact]
    public void Interval_binds_from_the_ReservationExpiry_section()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["ReservationExpiry:Interval"] = "00:05:00" })
            .Build();
        var options = new ReservationExpiryOptions();

        configuration.GetSection("ReservationExpiry").Bind(options);

        Assert.Equal(TimeSpan.FromMinutes(5), options.Interval);
    }

    private static ReservationExpiryService Create(
        RunCounter run, TimeProvider time, TimeSpan interval, ILogger<ReservationExpiryService> logger)
    {
        var services = new ServiceCollection();
        services.AddScoped<IReservationExpiryProcessManager>(_ => new CountingManager(run));
        var provider = services.BuildServiceProvider();
        return new ReservationExpiryService(
            provider.GetRequiredService<IServiceScopeFactory>(),
            time,
            Options.Create(new ReservationExpiryOptions { Interval = interval }),
            logger);
    }

    private sealed class TimerSignalTimeProvider : FakeTimeProvider
    {
        private readonly TaskCompletionSource created = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task TimerCreated => created.Task;

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            var timer = base.CreateTimer(callback, state, dueTime, period);
            created.TrySetResult();
            return timer;
        }
    }

    private sealed class RunCounter
    {
        private int count;

        public int Count => Volatile.Read(ref count);

        public int ThrowOnRun { get; init; }

        public int Increment() => Interlocked.Increment(ref count);

        public async Task WaitForAsync(int expected)
        {
            var deadline = DateTime.UtcNow.AddSeconds(5);
            while (Count < expected && DateTime.UtcNow < deadline)
                await Task.Delay(10);

            Assert.True(Count >= expected, $"Expected {expected} runs but saw {Count}.");
        }
    }

    private sealed class CountingManager(RunCounter run) : IReservationExpiryProcessManager
    {
        public Task RunOnceAsync(CancellationToken cancellationToken)
        {
            var n = run.Increment();
            if (n == run.ThrowOnRun)
                throw new InvalidOperationException("run failed");

            return Task.CompletedTask;
        }
    }
}
