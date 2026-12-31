using Microsoft.Extensions.Logging.Abstractions;
using TSQR.Common.Events;
using TSQR.ToolLibrary.Application;
using TSQR.ToolLibrary.Application.Security;
using TSQR.ToolLibrary.Application.Member.Commands;
using TSQR.ToolLibrary.Application.Member.Names;
using TSQR.ToolLibrary.Domain.Aggregates.MemberAggregate;

namespace TSQR.ToolLibrary.Domain.UnitTests;

public class RegisterMemberCommandHandlerNameTests
{
    [Fact]
    public async Task Registration_WritesTheTypedNameForTheAssignedIdBeforeTheCommit()
    {
        var log = new List<string>();
        var writer = new RecordingNameWriter(log);
        var handler = CreateHandler(writer, new AssigningRepository(7, log), log);

        var result = await handler.ExecuteAsync(Command("Ada", "Marie", "Lovelace"), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var saved = Assert.Single(writer.Saved);
        Assert.Equal(new MemberId(7), saved.MemberId);
        Assert.Equal("Ada Marie Lovelace", saved.FullName);
        Assert.True(log.IndexOf("name") > log.IndexOf("add"));
        Assert.True(log.IndexOf("name") < log.IndexOf("commit"));
    }

    [Fact]
    public async Task FailedRegistration_WritesNoTypedName()
    {
        var log = new List<string>();
        var writer = new RecordingNameWriter(log);
        var handler = CreateHandler(writer, new AssigningRepository(7, log), log);

        var result = await handler.ExecuteAsync(Command("Ada", "", ""), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Empty(writer.Saved);
        Assert.DoesNotContain("commit", log);
    }

    private static RegisterMemberCommand Command(string first, string middle, string last) =>
        new(first, middle, last, 0, "", "ada@example.com", "555-0100", MemberStatus.Active);

    private static RegisterMemberCommandHandler CreateHandler(
        RecordingNameWriter writer, AssigningRepository repository, List<string> log)
    {
        var orchestrator = new DomainEventOrchestrator(
            new LoggingUnitOfWork(log),
            new NoopDispatcher(),
            new DomainEventCollector(),
            NullLogger<DomainEventOrchestrator>.Instance);

        var constructor = Assert.Single(typeof(RegisterMemberCommandHandler).GetConstructors());
        var arguments = constructor.GetParameters().Select(parameter => parameter.ParameterType switch
        {
            var t when t == typeof(IMemberNameWriter) => (object)writer,
            var t when t == typeof(IRepository<Member, MemberId>) => repository,
            var t when t == typeof(ICurrentCommunity) => new FakeCurrentCommunity(1),
            var t when t == typeof(DomainEventOrchestrator) => orchestrator,
            var t => throw new InvalidOperationException($"Unexpected dependency {t}."),
        }).ToArray();

        return (RegisterMemberCommandHandler)constructor.Invoke(arguments);
    }

    private sealed class RecordingNameWriter(List<string> log) : IMemberNameWriter
    {
        public List<(MemberId MemberId, string FullName)> Saved { get; } = [];

        public Task SaveTypedNameAsync(MemberId memberId, string fullName, CancellationToken cancellationToken = default)
        {
            log.Add("name");
            Saved.Add((memberId, fullName));
            return Task.CompletedTask;
        }
    }

    private sealed class AssigningRepository(int id, List<string> log) : IRepository<Member, MemberId>
    {
        public Task<Member?> GetByIdAsync(MemberId memberId, CancellationToken cancellationToken = default) =>
            Task.FromResult<Member?>(null);

        public Task AddAsync(Member entity, CancellationToken cancellationToken = default)
        {
            log.Add("add");
            entity.SetAssignedId(new MemberId(id));
            return Task.CompletedTask;
        }

        public void Update(Member entity) { }

        public void Delete(Member entity) { }
    }

    private sealed class LoggingUnitOfWork(List<string> log) : IUnitOfWork
    {
        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            log.Add("commit");
            return Task.FromResult(1);
        }
    }

    private sealed class NoopDispatcher : IDomainEventDispatcher
    {
        public ValueTask DispatchAsync(IReadOnlyCollection<IDomainEvent> domainEvents, CancellationToken cancellationToken = default) =>
            ValueTask.CompletedTask;

        public ValueTask DispatchPostCommitAsync(IReadOnlyCollection<IDomainEvent> domainEvents, CancellationToken cancellationToken = default) =>
            ValueTask.CompletedTask;
    }
}
