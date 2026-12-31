using System.ComponentModel.DataAnnotations;
using TSQR.ToolLibrary.WebApi.Controllers.Dtos;

namespace TSQR.ToolLibrary.Domain.UnitTests;

public class RegisterMemberRequestValidationTests
{
    [Fact]
    public void ARequestWithoutAgeAndAddress_IsValid()
    {
        var request = new RegisterMemberRequest("Ada", "", "Lovelace", Email: "a@example.com", PhoneNumber: "555-0100", Status: 1);

        Assert.Empty(Validate(request));
    }

    [Fact]
    public void AnAgeAbove150_IsInvalid()
    {
        var request = new RegisterMemberRequest("Ada", "", "Lovelace", Age: 151, Email: "a@example.com", PhoneNumber: "555-0100", Status: 1);

        Assert.NotEmpty(Validate(request));
    }

    private static List<ValidationResult> Validate(RegisterMemberRequest request)
    {
        var results = new List<ValidationResult>();
        var constructor = typeof(RegisterMemberRequest).GetConstructors().Single();
        foreach (var parameter in constructor.GetParameters())
        {
            var property = typeof(RegisterMemberRequest).GetProperty(parameter.Name!)!;
            var value = property.GetValue(request);
            var attributes = parameter.GetCustomAttributes(typeof(ValidationAttribute), true).Cast<ValidationAttribute>();
            Validator.TryValidateValue(value, new ValidationContext(request) { MemberName = parameter.Name }, results, attributes);
        }

        return results;
    }
}
