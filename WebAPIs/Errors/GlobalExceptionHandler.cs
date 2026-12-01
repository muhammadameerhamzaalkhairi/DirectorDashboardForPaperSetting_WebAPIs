using System.Security.Claims;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using WebAPIs.Data;

namespace WebAPIs.Errors;

// * One place that turns every exception into a consistent ErrorResponse.
// ! Never return exception details or stack traces to the client.
public class GlobalExceptionHandler : IExceptionHandler
{
    // ? Error numbers THROWn by stored procedures when the actor's role or delegation is not allowed
    private const int SqlRoleNotAllowed = 51001;
    private const int SqlDelegationInvalid = 51040;

    // ? SQL Server errors for a duplicate key in a unique index or constraint
    private const int SqlUniqueIndexViolation = 2601;
    private const int SqlUniqueConstraintViolation = 2627;

    // ? SQL Server reserves numbers below 50000; THROW in our procedures uses 50000 and above
    private const int FirstUserDefinedSqlError = 50000;

    private readonly ILogger<GlobalExceptionHandler> _logger;
    private readonly IServiceScopeFactory _scopeFactory;

    public GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger, IServiceScopeFactory scopeFactory)
    {
        _logger = logger;
        _scopeFactory = scopeFactory;
    }

    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        string traceId = httpContext.TraceIdentifier;

        // * Expected failures raised by our own services
        if (exception is ApiException apiException)
        {
            await WriteErrorAsync(httpContext, apiException.StatusCode, apiException.Code, apiException.Message, cancellationToken, apiException.Errors);
            return true;
        }

        // * Malformed requests rejected by the server (for example an oversized body)
        if (exception is BadHttpRequestException badRequest)
        {
            await WriteErrorAsync(httpContext, badRequest.StatusCode, ErrorCodes.RequestRejected, "The request could not be read.", cancellationToken);
            return true;
        }

        SqlException? sqlException = FindSqlException(exception);

        // * Unique index violations (for example two simultaneous identical grants) are conflicts, not crashes
        if (sqlException != null && (sqlException.Number == SqlUniqueIndexViolation || sqlException.Number == SqlUniqueConstraintViolation))
        {
            _logger.LogWarning("Duplicate key rejected for {Method} {Path} (trace {TraceId})", httpContext.Request.Method, httpContext.Request.Path, traceId);
            await WriteErrorAsync(httpContext, StatusCodes.Status409Conflict, ErrorCodes.Conflict, "A matching record already exists.", cancellationToken);
            return true;
        }

        // * Business rules enforced by stored procedures (THROW 5xxxx, 'readable message')
        if (sqlException != null && sqlException.Number >= FirstUserDefinedSqlError)
        {
            int statusCode = StatusCodes.Status400BadRequest;
            string code = ErrorCodes.RequestRejected;
            if (sqlException.Number == SqlRoleNotAllowed || sqlException.Number == SqlDelegationInvalid)
            {
                statusCode = StatusCodes.Status403Forbidden;
                code = ErrorCodes.Forbidden;
            }

            _logger.LogWarning("Stored procedure rejected {Method} {Path} with SQL error {Number} (trace {TraceId})",
                httpContext.Request.Method, httpContext.Request.Path, sqlException.Number, traceId);
            await WriteErrorAsync(httpContext, statusCode, code, sqlException.Message, cancellationToken);
            return true;
        }

        // * Anything else is unexpected: log it, record it in ERROR_LOG and hide the details
        _logger.LogError(exception, "Unhandled exception for {Method} {Path} (trace {TraceId})",
            httpContext.Request.Method, httpContext.Request.Path, traceId);
        await TryLogToDatabaseAsync(httpContext, exception, traceId);

        await WriteErrorAsync(httpContext, StatusCodes.Status500InternalServerError, ErrorCodes.ServerError,
            "An unexpected error occurred. Quote the trace ID if you report this problem.", cancellationToken);
        return true;
    }

    // ? EF Core wraps SQL errors, so search the inner exceptions as well
    private static SqlException? FindSqlException(Exception exception)
    {
        Exception? current = exception;
        while (current != null)
        {
            if (current is SqlException sqlException)
            {
                return sqlException;
            }

            current = current.InnerException;
        }

        return null;
    }

    // * Record the failure through the existing dbo.usp_LogError procedure
    // ! A logging failure must never replace the original error response
    private async Task TryLogToDatabaseAsync(HttpContext httpContext, Exception exception, string traceId)
    {
        try
        {
            int? actorId = null;
            string? userIdText = httpContext.User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (int.TryParse(userIdText, out int parsedUserId))
            {
                actorId = parsedUserId;
            }

            // ? Path only: the query string and body may contain personal data
            string requestPath = httpContext.Request.Method + " " + httpContext.Request.Path;
            string errorMessage = exception.Message;
            string stackTrace = exception.ToString();

            using IServiceScope scope = _scopeFactory.CreateScope();
            BiitDbContext db = scope.ServiceProvider.GetRequiredService<BiitDbContext>();
            await db.Database.ExecuteSqlInterpolatedAsync(
                $"EXEC dbo.usp_LogError @ErrorSource = {"API"}, @ErrorMessage = {errorMessage}, @StackTrace = {stackTrace}, @RequestPath = {requestPath}, @TraceId = {traceId}, @ActorId = {actorId}");
        }
        catch (Exception loggingException)
        {
            _logger.LogError(loggingException, "Could not write the error to ERROR_LOG (trace {TraceId})", traceId);
        }
    }

    private static async Task WriteErrorAsync(HttpContext httpContext, int statusCode, string code, string message, CancellationToken cancellationToken,
        Dictionary<string, string[]>? errors = null)
    {
        httpContext.Response.StatusCode = statusCode;
        ErrorResponse body = new ErrorResponse(code, message, httpContext.TraceIdentifier);
        body.Errors = errors;
        await httpContext.Response.WriteAsJsonAsync(body, cancellationToken);
    }
}
