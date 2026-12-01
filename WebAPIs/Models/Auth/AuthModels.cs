using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace WebAPIs.Models.Auth;

// * Role codes stored in dbo.ROLE.role_code
public static class RoleCodes
{
    public const string Teacher = "TEACHER";
    public const string Hod = "HOD";
    public const string Director = "DIRECTOR";
    public const string DataCell = "DATA_CELL";
}

// * Claim names the session authentication handler adds for the signed-in user
public static class SessionClaimTypes
{
    public const string SessionId = "session_id";
    public const string UserRoleId = "user_role_id";
    public const string DepartmentId = "department_id";
}

// * POST /api/auth/login body
public class LoginRequest
{
    [Required]
    [EmailAddress]
    [MaxLength(256)]
    public string Email { get; set; } = "";

    [Required]
    [MaxLength(256)]
    public string Password { get; set; } = "";
}

// * POST /api/auth/switch-role body
public class SwitchRoleRequest
{
    [Range(1, int.MaxValue)]
    public int UserRoleId { get; set; }
}

// * One active role the user holds (dbo.vw_ActiveUserRole)
public class UserRoleResponse
{
    public int UserRoleId { get; set; }

    public string RoleCode { get; set; } = "";

    public int? DepartmentId { get; set; }
}

// * The signed-in user, their active role and the roles they can switch to
public class SessionInfoResponse
{
    public int UserId { get; set; }

    public string FullName { get; set; } = "";

    public string Email { get; set; } = "";

    public UserRoleResponse? ActiveRole { get; set; }

    public List<UserRoleResponse> Roles { get; set; } = new List<UserRoleResponse>();
}

// * Login result: send SessionId in the X-Session-Id header on later requests
public class LoginResponse
{
    public string SessionId { get; set; } = "";

    public DateTime ExpiresAfterIdleUtc { get; set; }

    public SessionInfoResponse Session { get; set; } = new SessionInfoResponse();
}

// * Row returned by dbo.usp_GetLoginRecord
// ! Holds the stored credential: never return or log this object
public class LoginRecord
{
    [Column("user_id")]
    public int UserId { get; set; }

    [Column("password_hash")]
    public string PasswordHash { get; set; } = "";

    [Column("is_active")]
    public bool IsActive { get; set; }
}
