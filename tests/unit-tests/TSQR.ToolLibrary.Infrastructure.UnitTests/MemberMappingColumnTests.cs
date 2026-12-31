using System.Reflection;
using TSQR.ToolLibrary.Domain.Aggregates.MemberAggregate;
using TSQR.ToolLibrary.Infrastructure.Persistence.Relational.Abstractions;
using TSQR.ToolLibrary.Infrastructure.Persistence.Relational.Dapper.Mappings;

namespace TSQR.ToolLibrary.Infrastructure.UnitTests;

public sealed class MemberMappingColumnTests
{
    private static readonly string[] Removed = ["FirstName", "MiddleName", "LastName", "Age", "Address"];
    private static readonly MemberMapping Mapping = new();

    private static Member NewMember() =>
        Member.Create(
            new MemberId(7), "ida@example.test", "555-0199", MemberStatus.Active,
            true, new MemberId(1), DateTime.UtcNow, communityId: 1);

    private static void AssertNoRemovedColumn(string sql)
    {
        foreach (var column in Removed)
            Assert.DoesNotMatch($@"\b{column}\b", sql);
    }

    private static void AssertNoRemovedProperty(object parameters)
    {
        var names = parameters.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance).Select(p => p.Name);
        foreach (var column in Removed)
            Assert.DoesNotContain(column, names);
    }

    [Fact]
    public void The_member_insert_omits_the_old_columns()
    {
        AssertNoRemovedColumn(Mapping.InsertSql);
        AssertNoRemovedProperty(Mapping.ToInsertParameters(NewMember()));
    }

    [Fact]
    public void An_update_of_an_old_member_keeps_its_old_columns()
    {
        var member = NewMember();
        Assert.True(member.Suspend().IsSuccess);

        AssertNoRemovedColumn(Mapping.UpdateSql);
        AssertNoRemovedProperty(Mapping.ToUpdateParameters(member));
    }

    [Fact]
    public async Task A_stored_member_with_an_invalid_email_and_phone_still_loads()
    {
        var member = await Mapping.GetByIdAsync(new RowConnection("old-address", "n/a"), new MemberId(7), 1);

        Assert.NotNull(member);
        Assert.Equal("old-address", member.Email.Value);
        Assert.Equal("n/a", member.PhoneNumber.Value);
    }

    [Fact]
    public async Task The_member_select_does_not_read_the_old_columns()
    {
        var connection = new RowConnection("ida@example.test", "555-0199");

        await Mapping.GetByIdAsync(connection, new MemberId(7), 1);

        AssertNoRemovedColumn(connection.LastSql!);
    }

    private sealed class RowConnection(string email, string phone) : ISqlConnection
    {
        public string? LastSql { get; private set; }

        public Task<T?> QuerySingleOrDefaultAsync<T>(string sql, object? parameters = null)
        {
            LastSql = sql;
            var row = Activator.CreateInstance(typeof(T), nonPublic: true)!;
            var values = new Dictionary<string, object?>
            {
                ["Id"] = new MemberId(7),
                ["Email"] = email,
                ["PhoneNumber"] = phone,
                ["Status"] = MemberStatus.Active,
                ["IsVerified"] = true,
                ["RowVersion"] = 1L,
            };
            foreach (var pair in values)
                typeof(T).GetProperty(pair.Key)!.SetValue(row, pair.Value);

            return Task.FromResult((T?)row);
        }

        public void Dispose() { }
        public Task<IEnumerable<T>> QueryAsync<T>(string sql, object? parameters = null) => throw new NotSupportedException();
        public Task<T> ExecuteScalarAsync<T>(string sql, object? parameters = null) => throw new NotSupportedException();
        public Task<int> ExecuteAsync(string sql, object? parameters = null) => throw new NotSupportedException();
        public IEnumerable<T> Query<T>(string sql, object? parameters = null) => throw new NotSupportedException();
        public T? QuerySingleOrDefault<T>(string sql, object? parameters = null) => throw new NotSupportedException();
        public T ExecuteScalar<T>(string sql, object? parameters = null) => throw new NotSupportedException();
        public int Execute(string sql, object? parameters = null) => throw new NotSupportedException();
    }
}
