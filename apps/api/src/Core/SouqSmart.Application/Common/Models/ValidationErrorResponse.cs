namespace SouqSmart.Application.Common.Models;

public class ValidationMessage
{
    public string Field { get; set; } = null!;

    public IEnumerable<string> Errors { get; set; } = [];
}

public class ValidationErrorResponse : ErrorResponse
{
    public IEnumerable<ValidationMessage> Errors { get; set; } = [];
}
