using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace WebAPIs.Errors;

// * Builds ErrorResponse bodies for responses that would otherwise be empty or use another shape.
public static class ErrorResponseWriter
{
    // * Used by UseStatusCodePages for empty 4xx responses such as an unknown route (404)
    public static async Task WriteStatusCodeErrorAsync(StatusCodeContext statusCodeContext)
    {
        HttpResponse response = statusCodeContext.HttpContext.Response;
        string code = ErrorCodes.RequestRejected;
        string message = "The request could not be completed.";

        if (response.StatusCode == StatusCodes.Status401Unauthorized)
        {
            code = ErrorCodes.SignInRequired;
            message = "Sign in to continue.";
        }
        else if (response.StatusCode == StatusCodes.Status403Forbidden)
        {
            code = ErrorCodes.Forbidden;
            message = "You do not have permission for this action.";
        }
        else if (response.StatusCode == StatusCodes.Status404NotFound)
        {
            code = ErrorCodes.NotFound;
            message = "The requested resource was not found.";
        }
        else if (response.StatusCode == StatusCodes.Status405MethodNotAllowed)
        {
            code = ErrorCodes.MethodNotAllowed;
            message = "This HTTP method is not allowed for this endpoint.";
        }
        else if (response.StatusCode == StatusCodes.Status415UnsupportedMediaType)
        {
            code = ErrorCodes.UnsupportedMediaType;
            message = "The request content type is not supported.";
        }

        ErrorResponse body = new ErrorResponse(code, message, statusCodeContext.HttpContext.TraceIdentifier);
        await response.WriteAsJsonAsync(body);
    }

    // * Used by [ApiController] when model binding or validation fails (400)
    public static IActionResult CreateValidationErrorResult(ActionContext actionContext)
    {
        Dictionary<string, string[]> fieldErrors = new Dictionary<string, string[]>();
        foreach (var entry in actionContext.ModelState)
        {
            if (entry.Value.Errors.Count == 0)
            {
                continue;
            }

            List<string> messages = new List<string>();
            foreach (var error in entry.Value.Errors)
            {
                // ? Binding errors sometimes carry only an exception; never expose its text
                string text = string.IsNullOrWhiteSpace(error.ErrorMessage) ? "The value is not valid." : error.ErrorMessage;
                messages.Add(text);
            }

            fieldErrors[entry.Key] = messages.ToArray();
        }

        ErrorResponse body = new ErrorResponse(ErrorCodes.ValidationFailed, "One or more fields are invalid.", actionContext.HttpContext.TraceIdentifier);
        body.Errors = fieldErrors;
        return new BadRequestObjectResult(body);
    }
}
