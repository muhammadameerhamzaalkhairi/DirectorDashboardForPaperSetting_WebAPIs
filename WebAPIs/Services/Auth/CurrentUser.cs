using System.Security.Claims;
using WebAPIs.Errors;
using WebAPIs.Models.Auth;

namespace WebAPIs.Services.Auth;

// * Reads the signed-in user's details from the claims set by SessionAuthenticationHandler
public static class CurrentUser
{
    public static int GetUserId(ClaimsPrincipal user)
    {
        string? value = user.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!int.TryParse(value, out int userId))
        {
            throw new ApiException(StatusCodes.Status401Unauthorized, ErrorCodes.SignInRequired, "Sign in to continue.");
        }

        return userId;
    }

    public static string GetSessionId(ClaimsPrincipal user)
    {
        string? value = user.FindFirstValue(SessionClaimTypes.SessionId);
        if (string.IsNullOrEmpty(value))
        {
            throw new ApiException(StatusCodes.Status401Unauthorized, ErrorCodes.SignInRequired, "Sign in to continue.");
        }

        return value;
    }

    // ? Null when the session's active role has ended since sign-in
    public static int? GetActiveUserRoleId(ClaimsPrincipal user)
    {
        string? value = user.FindFirstValue(SessionClaimTypes.UserRoleId);
        if (int.TryParse(value, out int userRoleId))
        {
            return userRoleId;
        }

        return null;
    }
}
