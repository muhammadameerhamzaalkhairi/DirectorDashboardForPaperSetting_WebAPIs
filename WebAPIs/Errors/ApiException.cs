namespace WebAPIs.Errors;

// * Thrown by services for expected failures (wrong password, missing record, conflict).
// ? The global exception handler turns it into an ErrorResponse with this status code.
public class ApiException : Exception
{
    public int StatusCode { get; }

    public string Code { get; }

    // ? Optional details, for example row errors keyed by "Sheet row N"
    public Dictionary<string, string[]>? Errors { get; }

    public ApiException(int statusCode, string code, string message, Dictionary<string, string[]>? errors = null) : base(message)
    {
        StatusCode = statusCode;
        Code = code;
        Errors = errors;
    }
}
