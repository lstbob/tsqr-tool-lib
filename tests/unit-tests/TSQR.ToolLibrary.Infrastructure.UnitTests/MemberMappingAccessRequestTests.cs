using TSQR.ToolLibrary.Domain.Aggregates.MemberAggregate;
using System.Reflection;
using TSQR.ToolLibrary.Infrastructure.Persistence.Relational.Abstractions;
using TSQR.ToolLibrary.Infrastructure.Persistence.Relational.Dapper.Mappings;

namespace TSQR.ToolLibrary.Infrastructure.UnitTests;

public sealed class MemberMappingAccessRequestTests
{
    private static readonly MemberMapping Mapping = new();

    private static Member NewMember() =>
        Member.Create(
            new MemberId(7), "Ida", "Integration", "Tester", 30, "1 Test Street, Testville",
            "ida@example.test", "555-0199", MemberStatus.Active, false, null, null);

    private static Member MemberWithPictureRequest()
    {
        var member = NewMember();
        var identification = Identification.Create(IdentificationType.PictureIdentification, "PIC-42").Value;
        Assert.True(member.RequestAccess(identification).IsSuccess);
        return member;
    }

    private static object? Read(object parameters, string name) =>
        parameters.GetType().GetProperty(name, BindingFlags.Public | BindingFlags.Instance)?.GetValue(parameters);

    [Fact]
    public void InsertAndUpdateSqlContainAccessRequestColumns()
    {
        foreach (var sql in new[] { Mapping.InsertSql, Mapping.UpdateSql })
        {
            foreach (var column in new[] { "AccessRequestStatus", "IdentificationType", "IdentificationReference" })
            {
                Assert.Contains(column, sql, StringComparison.Ordinal);
                Assert.Contains("@" + column, sql, StringComparison.Ordinal);
            }
        }
    }

    [Fact]
    public void InsertAndUpdateParametersCarryAccessRequestAfterRequestAccess()
    {
        var member = MemberWithPictureRequest();

        foreach (var parameters in new[] { Mapping.ToInsertParameters(member), Mapping.ToUpdateParameters(member) })
        {
            Assert.Equal(AccessRequestStatus.Pending, Assert.IsType<AccessRequestStatus>(Read(parameters, "AccessRequestStatus")));
            Assert.Equal(IdentificationType.PictureIdentification, Assert.IsType<IdentificationType>(Read(parameters, "IdentificationType")));
            Assert.Equal("PIC-42", Read(parameters, "IdentificationReference"));
        }
    }

    [Fact]
    public void ParametersForFreshMemberCarryNotSetAndNullIdentification()
    {
        var member = NewMember();

        foreach (var parameters in new[] { Mapping.ToInsertParameters(member), Mapping.ToUpdateParameters(member) })
        {
            Assert.Equal(AccessRequestStatus.NotSet, Assert.IsType<AccessRequestStatus>(Read(parameters, "AccessRequestStatus")));
            Assert.Null(Read(parameters, "IdentificationType"));
            Assert.Null(Read(parameters, "IdentificationReference"));
        }
    }

    [Fact]
    public async Task GetByIdRehydratesPendingStatusAndIdentification()
    {
        var db = new RowConnection(new()
        {
            ["AccessRequestStatus"] = AccessRequestStatus.Pending,
            ["IdentificationType"] = (IdentificationType?)IdentificationType.VideoIdentification,
            ["IdentificationReference"] = "VID-7",
        });

        var member = await Mapping.GetByIdAsync(db, new MemberId(7), 1);

        Assert.NotNull(member);
        Assert.Equal(AccessRequestStatus.Pending, member.AccessRequestStatus);
        Assert.NotNull(member.Identification);
        Assert.Equal(IdentificationType.VideoIdentification, member.Identification.Type);
        Assert.Equal("VID-7", member.Identification.Reference);
    }

    [Fact]
    public async Task GetByIdWithNullIdentificationColumnsGivesNullIdentification()
    {
        var db = new RowConnection(new()
        {
            ["AccessRequestStatus"] = AccessRequestStatus.NotSet,
            ["IdentificationType"] = null,
            ["IdentificationReference"] = null,
        });

        var member = await Mapping.GetByIdAsync(db, new MemberId(7), 1);

        Assert.NotNull(member);
        Assert.Equal(AccessRequestStatus.NotSet, member.AccessRequestStatus);
        Assert.Null(member.Identification);
    }

    [Fact]
    public async Task GetByIdWithNullTypeOrReferenceGivesNullIdentification()
    {
        foreach (var values in new[]
        {
            new Dictionary<string, object?>
            {
                ["AccessRequestStatus"] = AccessRequestStatus.Pending,
                ["IdentificationType"] = null,
                ["IdentificationReference"] = "VID-7",
            },
            new Dictionary<string, object?>
            {
                ["AccessRequestStatus"] = AccessRequestStatus.Pending,
                ["IdentificationType"] = (IdentificationType?)IdentificationType.VideoIdentification,
                ["IdentificationReference"] = null,
            },
        })
        {
            var member = await Mapping.GetByIdAsync(new RowConnection(values), new MemberId(7), 1);

            Assert.NotNull(member);
            Assert.Null(member.Identification);
        }
    }

    private sealed class RowConnection(Dictionary<string, object?> extra) : ISqlConnection
    {
        public Task<T?> QuerySingleOrDefaultAsync<T>(string sql, object? parameters = null)
        {
            var row = Activator.CreateInstance(typeof(T), nonPublic: true)!;
            var values = new Dictionary<string, object?>
            {
                ["Id"] = new MemberId(7),
                ["FirstName"] = "Ida",
                ["MiddleName"] = "Integration",
                ["LastName"] = "Tester",
                ["Age"] = 30,
                ["Address"] = "1 Test Street, Testville",
                ["Email"] = "ida@example.test",
                ["PhoneNumber"] = "555-0199",
                ["Status"] = MemberStatus.Active,
                ["IsVerified"] = false,
                ["RowVersion"] = 1L,
            };
            foreach (var pair in extra)
                values[pair.Key] = pair.Value;

            foreach (var pair in values)
            {
                var property = typeof(T).GetProperty(pair.Key)
                    ?? throw new InvalidOperationException($"{typeof(T).Name} has no property {pair.Key}.");
                property.SetValue(row, pair.Value);
            }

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
