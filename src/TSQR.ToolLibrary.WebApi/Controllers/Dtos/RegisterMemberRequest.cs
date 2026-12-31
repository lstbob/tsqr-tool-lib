using System.ComponentModel.DataAnnotations;

namespace TSQR.ToolLibrary.WebApi.Controllers.Dtos;

public record RegisterMemberRequest(
    [Required][StringLength(100)] string FirstName,
    [StringLength(100)] string MiddleName,
    [Required][StringLength(100)] string LastName,
    [Required][StringLength(200)] string Email,
    [Required][StringLength(50)] string PhoneNumber,
    [Range(1, 99)] int Status,
    [Range(0, 150)] int? Age = null,
    [StringLength(500)] string? Address = null,
    DateTime? MembershipStartDate = null,
    int? MembershipType = null);
