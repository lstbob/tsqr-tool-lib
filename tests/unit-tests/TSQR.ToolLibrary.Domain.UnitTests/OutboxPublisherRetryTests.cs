using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using TSQR.Common.Messaging;
using TSQR.ToolLibrary.WebApi.Messaging;

namespace TSQR.ToolLibrary.Domain.UnitTests;

public class OutboxPublisherRetryTests
{
    [Fact]
    public async Task ASuccessfulPublishMarksTheMessageProcessed()
    {
        var store = new InMemoryOutboxStore(NewMessage());
        var transport = new FakeTransport();

        await RunPassesAsync(store, transport, () => store.Processed.Count == 1);

        Assert.Equal(1, transport.Published);
        Assert.Empty(store.Failures);
    }

    [Fact]
    public async Task ATransportFailureLeavesTheMessageUnprocessedAndRecordsTheFailure()
    {
        var message = NewMessage();
        var store = new InMemoryOutboxStore(message);
        var transport = new FakeTransport { Reachable = false };

        await RunPassesAsync(store, transport, () => store.Failures.Count >= 1);

        Assert.Empty(store.Processed);
        Assert.Equal(message.EventId, store.Failures.First().Key);
        Assert.Contains("broker down", store.Failures.First().Value);
    }

    [Fact]
    public async Task AfterTheTransportRecoversThePendingMessageIsPublishedAndMarkedProcessed()
    {
        var store = new InMemoryOutboxStore(NewMessage());
        var transport = new FakeTransport { Reachable = false };

        await RunPassesAsync(store, transport, () => store.Failures.Count >= 1, () => transport.Reachable = true,
            () => store.Processed.Count == 1);

        Assert.Equal(1, transport.Published);
        Assert.Single(store.Processed);
    }

    private static OutboxMessage NewMessage() =>
        new(Guid.NewGuid(), "Test.Event", "{}", DateTime.UtcNow, 0, null);

    private static async Task RunPassesAsync(
        InMemoryOutboxStore store,
        FakeTransport transport,
        Func<bool> firstCondition,
        Action? between = null,
        Func<bool>? secondCondition = null)
    {
        var services = new ServiceCollection()
            .AddScoped<IOutboxStore>(_ => store)
            .AddScoped<IIntegrationEventTransport>(_ => transport)
            .AddScoped<IUnitOfWork, FakeUnitOfWork>()
            .BuildServiceProvider();
        var service = new OutboxPublisherService(
            services.GetRequiredService<IServiceScopeFactory>(),
            NullLogger<OutboxPublisherService>.Instance);

        await service.StartAsync(CancellationToken.None);
        try
        {
            await WaitForAsync(firstCondition);
            if (between is not null)
            {
                between();
                await WaitForAsync(secondCondition!);
            }
        }
        finally
        {
            await service.StopAsync(CancellationToken.None);
        }
    }

    private static async Task WaitForAsync(Func<bool> condition)
    {
        var deadline = DateTime.UtcNow.AddSeconds(20);
        while (!condition() && DateTime.UtcNow < deadline)
        {
            await Task.Delay(50);
        }

        Assert.True(condition(), "The outbox publisher did not reach the expected state in time.");
    }

    private sealed class FakeTransport : IIntegrationEventTransport
    {
        public volatile bool Reachable = true;
        private int _published;
        public int Published => _published;

        public Task PublishAsync(OutboxMessage message, CancellationToken cancellationToken = default)
        {
            if (!Reachable)
                throw new InvalidOperationException("broker down");

            Interlocked.Increment(ref _published);
            return Task.CompletedTask;
        }
    }

    private sealed class FakeUnitOfWork : IUnitOfWork
    {
        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) => Task.FromResult(0);
    }

    private sealed class InMemoryOutboxStore(OutboxMessage message) : IOutboxStore
    {
        private readonly object _gate = new();
        private readonly Dictionary<Guid, string> _failures = [];
        private readonly HashSet<Guid> _processed = [];

        public IReadOnlyDictionary<Guid, string> Failures
        {
            get { lock (_gate) return new Dictionary<Guid, string>(_failures); }
        }

        public IReadOnlyCollection<Guid> Processed
        {
            get { lock (_gate) return _processed.ToList(); }
        }

        public Task EnqueueAsync(OutboxMessage m, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task<IReadOnlyCollection<OutboxMessage>> DequeueAsync(
            int batchSize,
            CancellationToken cancellationToken = default)
        {
            lock (_gate)
            {
                IReadOnlyCollection<OutboxMessage> result =
                    _processed.Contains(message.EventId) ? [] : [message];
                return Task.FromResult(result);
            }
        }

        public Task MarkProcessedAsync(Guid eventId, CancellationToken cancellationToken = default)
        {
            lock (_gate) _processed.Add(eventId);
            return Task.CompletedTask;
        }

        public Task MarkFailedAsync(Guid eventId, string error, CancellationToken cancellationToken = default)
        {
            lock (_gate) _failures[eventId] = error;
            return Task.CompletedTask;
        }
    }
}
