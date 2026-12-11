using System.ComponentModel.DataAnnotations;

namespace TSQR.ToolLibrary.WebApi.Controllers.Dtos;

public record RequestMemberAccessRequest(
    [Range(1, 99)] int IdentificationType,
    [Required][StringLength(200)] string IdentificationReference);
