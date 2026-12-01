namespace WebAPIs.Errors;

// * The single error shape returned by every endpoint.
// ? Errors lists field messages for validation failures and is null otherwise.
public class ErrorResponse
{
    public string Code { get; set; } = "";

    public string Message { get; set; } = "";

    public string? TraceId { get; set; }

    public Dictionary<string, string[]>? Errors { get; set; }

    public ErrorResponse()
    {
    }

    public ErrorResponse(string code, string message, string? traceId)
    {
        Code = code;
        Message = message;
        TraceId = traceId;
    }
}
