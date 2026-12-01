using System.ComponentModel.DataAnnotations;

namespace WebAPIs.Models.Staff;

// * One staff member in the Director and Data Cell staff lists
public class StaffSummaryResponse
{
    public int UserId { get; set; }

    public string StaffNumber { get; set; } = "";

    public string FullName { get; set; } = "";

    public string Email { get; set; } = "";

    public string? Designation { get; set; }

    public string? HomeDepartmentCode { get; set; }

    public bool IsActive { get; set; }

    public bool HasPhoto { get; set; }

    public List<StaffRoleResponse> ActiveRoles { get; set; } = new List<StaffRoleResponse>();
}

public class StaffRoleResponse
{
    public int UserRoleId { get; set; }

    public string RoleCode { get; set; } = "";

    public int? DepartmentId { get; set; }

    public string? DepartmentCode { get; set; }
}

public class DepartmentOption
{
    public int DepartmentId { get; set; }

    public string DepartmentCode { get; set; } = "";

    public string DepartmentName { get; set; } = "";
}

// * Whether one role can be granted to a staff member, and where
public class RoleOptionResponse
{
    public string RoleCode { get; set; } = "";

    public bool CanGrant { get; set; }

    // ? Why the role cannot be granted (null when it can)
    public string? Reason { get; set; }

    // ? HOD access is limited to one department, so HOD needs a department
    public bool DepartmentRequired { get; set; }

    // ? TEACHER and HOD may be scoped to a department; DIRECTOR and DATA_CELL never are
    public bool DepartmentAllowed { get; set; }

    // ? Departments where the staff member does not already hold this role
    public List<DepartmentOption> AvailableDepartments { get; set; } = new List<DepartmentOption>();

    public int? SuggestedDepartmentId { get; set; }
}

public class RoleOptionsResponse
{
    public int UserId { get; set; }

    public string FullName { get; set; } = "";

    public bool IsActive { get; set; }

    public List<StaffRoleResponse> ActiveRoles { get; set; } = new List<StaffRoleResponse>();

    public List<RoleOptionResponse> Options { get; set; } = new List<RoleOptionResponse>();
}

// * POST /api/director/role-grants
public class GrantRoleRequest
{
    [Range(1, int.MaxValue)]
    public int UserId { get; set; }

    [Required]
    [MaxLength(40)]
    public string RoleCode { get; set; } = "";

    public int? DepartmentId { get; set; }
}

// * PUT /api/director/staff/{userId}/active
public class SetStaffActiveRequest
{
    [Required]
    public bool? IsActive { get; set; }
}

// * PUT /api/datacell/staff/{userId}: corrections to imported details (no roles, no passwords)
public class UpdateStaffDetailsRequest
{
    [Required]
    [MaxLength(200)]
    public string FullName { get; set; } = "";

    [Required]
    [EmailAddress]
    [MaxLength(256)]
    public string Email { get; set; } = "";

    [MaxLength(100)]
    public string? Designation { get; set; }

    [MaxLength(30)]
    public string? PhoneNumber { get; set; }
}

// * Acting Director delegation
public class DelegationResponse
{
    public int DelegationId { get; set; }

    public int DelegateUserId { get; set; }

    public string DelegateName { get; set; } = "";

    public DateTime StartsAtUtc { get; set; }

    public DateTime EndsAtUtc { get; set; }

    public string StartsAtLocal { get; set; } = "";

    public string EndsAtLocal { get; set; } = "";

    public string? Reason { get; set; }

    // ? ACTIVE, SCHEDULED, EXPIRED or REVOKED
    public string Status { get; set; } = "";

    public DateTime? RevokedAtUtc { get; set; }
}

// * POST /api/director/delegations (times may carry any offset; they are stored as UTC)
public class GrantDelegationRequest
{
    [Range(1, int.MaxValue)]
    public int DelegateUserId { get; set; }

    [Required]
    public DateTimeOffset? StartsAt { get; set; }

    [Required]
    public DateTimeOffset? EndsAt { get; set; }

    [MaxLength(500)]
    public string? Reason { get; set; }
}
