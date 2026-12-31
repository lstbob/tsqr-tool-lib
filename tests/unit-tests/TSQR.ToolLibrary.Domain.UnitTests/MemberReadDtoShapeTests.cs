using TSQR.ToolLibrary.WebApi.Controllers.Dtos;

namespace TSQR.ToolLibrary.Domain.UnitTests;

public class MemberReadDtoShapeTests
{
    [Theory]
    [InlineData(typeof(MemberListItem))]
    [InlineData(typeof(MemberDetail))]
    public void The_member_read_models_have_only_the_full_name(Type type)
    {
        var names = type.GetProperties().Select(p => p.Name).ToHashSet();

        Assert.Contains("FullName", names);
        foreach (var removed in new[] { "FirstName", "MiddleName", "LastName", "Age", "Address" })
            Assert.DoesNotContain(removed, names);
    }
}
