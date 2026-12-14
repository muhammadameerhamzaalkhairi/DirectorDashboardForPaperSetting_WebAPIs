using Microsoft.EntityFrameworkCore;
using WebAPIs.Data;
using WebAPIs.Errors;
using WebAPIs.Models;
using WebAPIs.Models.Auth;

namespace WebAPIs.Services.Auth;

// * Login, logout, role switching and the current session details
public class AuthService
{
    private readonly BiitDbContext _db;
    private readonly SessionStore _sessionStore;
    private readonly PasswordVerifier _passwordVerifier;
    private readonly ILogger<AuthService> _logger;

    public AuthService(BiitDbContext db, SessionStore sessionStore, PasswordVerifier passwordVerifier, ILogger<AuthService> logger)
    {
        _db = db;
        _sessionStore = sessionStore;
        _passwordVerifier = passwordVerifier;
        _logger = logger;
    }

    public async Task<LoginResponse> LoginAsync(LoginRequest request)
    {
        string email = request.Email.Trim();

        // * Read the stored credential through the existing procedure
        List<LoginRecord> records = await _db.Database
            .SqlQuery<LoginRecord>($"EXEC dbo.usp_GetLoginRecord @Email = {email}")
            .ToListAsync();

        LoginRecord? record = records.FirstOrDefault();

        // ! Same answer for unknown email, wrong password and inactive account, so callers cannot probe accounts
        if (record == null || !record.IsActive || !_passwordVerifier.Verify(record.PasswordHash, request.Password))
        {
            _logger.LogInformation("Failed sign-in attempt");
            throw new ApiException(StatusCodes.Status401Unauthorized, ErrorCodes.InvalidCredentials, "Email or password is incorrect.");
        }

        // * A user needs at least one active role to use the system
        List<UserRoleResponse> roles = await GetActiveRolesAsync(record.UserId);
        if (roles.Count == 0)
        {
            throw new ApiException(StatusCodes.Status403Forbidden, ErrorCodes.NoActiveRole, "Your account has no active role. Contact the Director.");
        }

        // ? The first role becomes active; staff with several roles can switch later
        int activeUserRoleId = roles[0].UserRoleId;
        UserSession session = _sessionStore.CreateSession(record.UserId, activeUserRoleId);
        _logger.LogInformation("User {UserId} signed in", record.UserId);

        LoginResponse response = new LoginResponse();
        response.SessionId = session.SessionId;
        response.ExpiresAfterIdleUtc = session.LastSeenAtUtc.Add(_sessionStore.IdleTimeout);
        response.Session = await BuildSessionInfoAsync(record.UserId, activeUserRoleId, roles);
        return response;
    }

    public void Logout(string sessionId)
    {
        _sessionStore.RemoveSession(sessionId);
    }

    public async Task<SessionInfoResponse> GetSessionInfoAsync(int userId, int? activeUserRoleId)
    {
        List<UserRoleResponse> roles = await GetActiveRolesAsync(userId);
        return await BuildSessionInfoAsync(userId, activeUserRoleId, roles);
    }

    // * Switch the session to another role the user currently holds
    public async Task<SessionInfoResponse> SwitchRoleAsync(string sessionId, int userId, int userRoleId)
    {
        List<UserRoleResponse> roles = await GetActiveRolesAsync(userId);

        // ! Only roles that belong to this user and are active right now
        bool ownsRole = roles.Any(role => role.UserRoleId == userRoleId);
        if (!ownsRole)
        {
            throw new ApiException(StatusCodes.Status403Forbidden, ErrorCodes.Forbidden, "That role is not active for your account.");
        }

        _sessionStore.SetActiveRole(sessionId, userRoleId);
        return await BuildSessionInfoAsync(userId, userRoleId, roles);
    }

    private async Task<List<UserRoleResponse>> GetActiveRolesAsync(int userId)
    {
        // ? vw_ActiveUserRole keeps only active users and roles inside their validity dates
        // ORIGINAL LINQ (kept for reference)
        // List<VwActiveUserRole> rows = await _db.VwActiveUserRoles
        //     .AsNoTracking()
        //     .Where(role => role.UserId == userId)
        //     .OrderBy(role => role.UserRoleId)
        //     .ToListAsync();
        List<VwActiveUserRole> rows = await _db.VwActiveUserRoles
            .FromSqlInterpolated($@"
                SELECT user_role_id, user_id, role_code, department_id
                FROM dbo.vw_ActiveUserRole
                WHERE user_id = {userId}
                ORDER BY user_role_id")
            .AsNoTracking()
            .ToListAsync();

        List<UserRoleResponse> roles = new List<UserRoleResponse>();
        foreach (VwActiveUserRole row in rows)
        {
            roles.Add(new UserRoleResponse
            {
                UserRoleId = row.UserRoleId,
                RoleCode = row.RoleCode,
                DepartmentId = row.DepartmentId
            });
        }

        return roles;
    }

    private async Task<SessionInfoResponse> BuildSessionInfoAsync(int userId, int? activeUserRoleId, List<UserRoleResponse> roles)
    {
        // ! Select only display columns so the password hash is never read
        // ORIGINAL LINQ (kept for reference)
        // var user = await _db.AppUsers.AsNoTracking()
        //     .Where(u => u.UserId == userId)
        //     .Select(u => new { u.UserId, u.FullName, u.Email })
        //     .FirstOrDefaultAsync();
        List<SessionUserRow> userRows = await _db.Database
            .SqlQuery<SessionUserRow>($@"
                SELECT TOP (1) user_id AS UserId, full_name AS FullName, email AS Email
                FROM dbo.APP_USER
                WHERE user_id = {userId}")
            .ToListAsync();
        SessionUserRow? user = userRows.Count > 0 ? userRows[0] : null;
        if (user == null)
        {
            throw new ApiException(StatusCodes.Status401Unauthorized, ErrorCodes.SignInRequired, "Sign in to continue.");
        }

        SessionInfoResponse info = new SessionInfoResponse();
        info.UserId = user.UserId;
        info.FullName = user.FullName;
        info.Email = user.Email;
        info.Roles = roles;
        info.ActiveRole = roles.FirstOrDefault(role => role.UserRoleId == activeUserRoleId);
        return info;
    }

    // * One row of the signed-in user's display columns
    private class SessionUserRow
    {
        public int UserId { get; set; }

        public string FullName { get; set; } = null!;

        public string Email { get; set; } = null!;
    }
}
