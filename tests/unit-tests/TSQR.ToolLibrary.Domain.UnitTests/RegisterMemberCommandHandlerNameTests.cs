using System.Reflection;
using Microsoft.Extensions.Logging.Abstractions;
using TSQR.Common.Errors;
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
    public async Task Registration_writes_the_joined_typed_name_after_the_add_and_before_the_commit()
    {
        var log = new List<string>();
        var writer = new RecordingNameWriter(log);
        var handler = CreateHandler(writer, new AssigningRepository(7, log), log);

        var result = await handler.ExecuteAsync(Command(" Ada ", "", "Lovelace"), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var saved = Assert.Single(writer.Saved);
        Assert.Equal(new MemberId(7), saved.MemberId);
        Assert.Equal("Ada Lovelace", saved.FullName);
        Assert.True(log.IndexOf("name") > log.IndexOf("add"));
        Assert.True(log.IndexOf("name") < log.IndexOf("commit"));
    }

    [Fact]
    public async Task Registration_joins_first_middle_and_last_name_with_one_space()
    {
        var log = new List<string>();
        var writer = new RecordingNameWriter(log);
        var handler = CreateHandler(writer, new AssigningRepository(7, log), log);

        await handler.ExecuteAsync(Command("Ada", " Marie ", "Lovelace"), CancellationToken.None);

        Assert.Equal("Ada Marie Lovelace", Assert.Single(writer.Saved).FullName);
    }

    [Theory]
    [InlineData("", "Lovelace")]
    [InlineData("   ", "Lovelace")]
    [InlineData("Ada", "")]
    [InlineData("Ada", "   ")]
    public async Task Registration_without_a_first_or_last_name_fails(string first, string last)
    {
        var log = new List<string>();
        var writer = new RecordingNameWriter(log);
        var handler = CreateHandler(writer, new AssigningRepository(7, log), log);

        var result = await handler.ExecuteAsync(Command(first, "", last), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.IsType<ValidationError>(result.Error);
        Assert.Empty(writer.Saved);
        Assert.DoesNotContain("add", log);
        Assert.DoesNotContain("commit", log);
    }

    [Fact]
    public void The_register_handler_requires_the_name_writer()
    {
        var constructor = Assert.Single(typeof(RegisterMemberCommandHandler).GetConstructors());
        var parameter = Assert.Single(constructor.GetParameters(), p => p.ParameterType == typeof(IMemberNameWriter));

        Assert.False(parameter.HasDefaultValue);
        Assert.False(parameter.IsOptional);
        Assert.Equal(NullabilityState.NotNull, new NullabilityInfoContext().Create(parameter).WriteState);
    }

    [Fact]
    public void The_register_command_has_no_age_and_no_address()
    {
        var names = typeof(RegisterMemberCommand).GetProperties().Select(p => p.Name).ToHashSet();

        Assert.DoesNotContain("Age", names);
        Assert.DoesNotContain("Address", names);
    }

    private static RegisterMemberCommand Command(string first, string middle, string last) =>
        new(first, middle, last, "ada@example.com", "555-0100", MemberStatus.Active);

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
