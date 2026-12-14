using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using WebAPIs.Data;
using WebAPIs.Errors;
using WebAPIs.Models;
using WebAPIs.Models.Auth;

namespace WebAPIs.Services.Auth;

// * Resolves the signed-in user from the X-Session-Id header
// ? [Authorize] then answers 401 (no valid session) or 403 (active role not allowed).
public class SessionAuthenticationHandler : AuthenticationHandler<AuthenticationSchemeOptions>
{
    public const string SchemeName = "BiitSession";
    public const string HeaderName = "X-Session-Id";

    private readonly SessionStore _sessionStore;
    private readonly BiitDbContext _db;

    public SessionAuthenticationHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory loggerFactory,
        UrlEncoder encoder,
        SessionStore sessionStore,
        BiitDbContext db) : base(options, loggerFactory, encoder)
    {
        _sessionStore = sessionStore;
        _db = db;
    }

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        // * No header means the caller has not signed in
        string sessionId = Request.Headers[HeaderName].ToString().Trim();

        // ? Browsers cannot set headers on WebSocket connections, so SignalR sends the session id as
        // ? ?access_token=... ; this is accepted on hub paths only, never on ordinary API routes
        // ? The SignalR client sends the same id as "Authorization: Bearer ..." on its negotiate request
        if (string.IsNullOrEmpty(sessionId) && Request.Path.StartsWithSegments("/hubs"))
        {
            string authorization = Request.Headers.Authorization.ToString();
            sessionId = authorization.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase)
                ? authorization.Substring("Bearer ".Length).Trim()
                : Request.Query["access_token"].ToString().Trim();
        }
        if (string.IsNullOrEmpty(sessionId))
        {
            return AuthenticateResult.NoResult();
        }

        UserSession? session = _sessionStore.GetActiveSession(sessionId);
        if (session == null)
        {
            return AuthenticateResult.Fail("Session is missing or expired.");
        }

        // ! Re-check the account on every request so deactivation takes effect immediately
        // ORIGINAL LINQ (kept for reference)
        // bool userIsActive = await _db.AppUsers
        //     .AsNoTracking()
        //     .AnyAsync(user => user.UserId == session.UserId && user.IsActive);
        List<bool> activeRows = await _db.Database
            .SqlQuery<bool>($@"
                SELECT CAST(CASE WHEN EXISTS (
                    SELECT 1 FROM dbo.APP_USER WHERE user_id = {session.UserId} AND is_active = 1
                ) THEN 1 ELSE 0 END AS bit) AS Value")
            .ToListAsync();
        bool userIsActive = activeRows[0];
        if (!userIsActive)
        {
            _sessionStore.RemoveSessionsForUser(session.UserId);
            return AuthenticateResult.Fail("Account is inactive.");
        }

        List<Claim> claims = new List<Claim>();
        claims.Add(new Claim(ClaimTypes.NameIdentifier, session.UserId.ToString()));
        claims.Add(new Claim(SessionClaimTypes.SessionId, session.SessionId));

        // ! Add the role claim only while the active role is still valid in vw_ActiveUserRole
        if (session.ActiveUserRoleId != null)
        {
            // ORIGINAL LINQ (kept for reference)
            // VwActiveUserRole? activeRole = await _db.VwActiveUserRoles
            //     .AsNoTracking()
            //     .FirstOrDefaultAsync(role => role.UserRoleId == session.ActiveUserRoleId && role.UserId == session.UserId);
            List<VwActiveUserRole> activeRoleRows = await _db.VwActiveUserRoles
                .FromSqlInterpolated($@"
                    SELECT TOP (1) user_role_id, user_id, role_code, department_id
                    FROM dbo.vw_ActiveUserRole
                    WHERE user_role_id = {session.ActiveUserRoleId} AND user_id = {session.UserId}")
                .AsNoTracking()
                .ToListAsync();
            VwActiveUserRole? activeRole = activeRoleRows.Count > 0 ? activeRoleRows[0] : null;

            if (activeRole != null)
            {
                claims.Add(new Claim(ClaimTypes.Role, activeRole.RoleCode));
                claims.Add(new Claim(SessionClaimTypes.UserRoleId, activeRole.UserRoleId.ToString()));
                if (activeRole.DepartmentId != null)
                {
                    claims.Add(new Claim(SessionClaimTypes.DepartmentId, activeRole.DepartmentId.Value.ToString()));
                }
            }
        }

        ClaimsIdentity identity = new ClaimsIdentity(claims, SchemeName);
        ClaimsPrincipal principal = new ClaimsPrincipal(identity);
        AuthenticationTicket ticket = new AuthenticationTicket(principal, SchemeName);
        return AuthenticateResult.Success(ticket);
    }

    // * 401: no session, or the session expired or was signed out
    protected override async Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        Response.StatusCode = StatusCodes.Status401Unauthorized;
        ErrorResponse body = new ErrorResponse(ErrorCodes.SignInRequired,
            "Sign in to continue. Your session is missing or has expired.", Context.TraceIdentifier);
        await Response.WriteAsJsonAsync(body);
    }

    // * 403: signed in, but the active role may not use this endpoint
    protected override async Task HandleForbiddenAsync(AuthenticationProperties properties)
    {
        Response.StatusCode = StatusCodes.Status403Forbidden;
        ErrorResponse body = new ErrorResponse(ErrorCodes.Forbidden,
            "Your active role does not allow this action.", Context.TraceIdentifier);
        await Response.WriteAsJsonAsync(body);
    }
}
