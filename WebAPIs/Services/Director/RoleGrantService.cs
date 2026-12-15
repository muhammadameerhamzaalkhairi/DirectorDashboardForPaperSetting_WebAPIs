using System.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using WebAPIs.Data;
using WebAPIs.Errors;
using WebAPIs.Models.Auth;
using WebAPIs.Models.Director;
using WebAPIs.Models.Staff;
using WebAPIs.Services.Auth;
using WebAPIs.Services.Common;
using WebAPIs.Services.Staff;

namespace WebAPIs.Services.Director;

// * Director's management of who holds which role
// ? Grants and role ends go through dbo.usp_GrantUserRole and dbo.usp_EndUserRole;
// ? the API adds the eligibility checks those procedures leave to the caller.
public class RoleGrantService
{
    private readonly BiitDbContext _db;
    private readonly StaffDirectoryService _staffDirectory;
    private readonly SessionStore _sessionStore;
    private readonly ILogger<RoleGrantService> _logger;

    public RoleGrantService(BiitDbContext db, StaffDirectoryService staffDirectory, SessionStore sessionStore, ILogger<RoleGrantService> logger)
    {
        _db = db;
        _staffDirectory = staffDirectory;
        _sessionStore = sessionStore;
        _logger = logger;
    }

    public async Task<List<RoleGrantResponse>> GetActiveRoleGrantsAsync()
    {
        // ? vw_ActiveUserRole already excludes inactive users and expired grants; join APP_USER for names
        // ORIGINAL LINQ (kept for reference)
        // List<RoleGrantResponse> grants = await (
        //     from role in _db.VwActiveUserRoles.AsNoTracking()
        //     join user in _db.AppUsers.AsNoTracking() on role.UserId equals user.UserId
        //     orderby user.FullName, role.RoleCode
        //     select new RoleGrantResponse
        //     {
        //         UserRoleId = role.UserRoleId,
        //         UserId = role.UserId,
        //         StaffNumber = user.StaffNumber,
        //         FullName = user.FullName,
        //         RoleCode = role.RoleCode,
        //         DepartmentId = role.DepartmentId
        //     }).ToListAsync();
        List<RoleGrantResponse> grants = await _db.Database
            .SqlQuery<RoleGrantResponse>($@"
                SELECT
                    r.user_role_id AS UserRoleId,
                    r.user_id AS UserId,
                    u.staff_number AS StaffNumber,
                    u.full_name AS FullName,
                    r.role_code AS RoleCode,
                    r.department_id AS DepartmentId
                FROM dbo.vw_ActiveUserRole AS r
                INNER JOIN dbo.APP_USER AS u ON u.user_id = r.user_id
                ORDER BY u.full_name, r.role_code")
            .ToListAsync();

        return grants;
    }

    // * Eligible role selection: which roles this staff member can be granted, and in which departments
    public async Task<RoleOptionsResponse> GetRoleOptionsAsync(int userId)
    {
        // ORIGINAL LINQ (kept for reference)
        // var user = await _db.AppUsers.AsNoTracking()
        //     .Where(u => u.UserId == userId)
        //     .Select(u => new { u.UserId, u.FullName, u.IsActive, u.HomeDepartmentId })
        //     .FirstOrDefaultAsync();
        List<OptionUserRow> userRows = await _db.Database
            .SqlQuery<OptionUserRow>($@"
                SELECT TOP (1)
                    user_id AS UserId,
                    full_name AS FullName,
                    is_active AS IsActive,
                    home_department_id AS HomeDepartmentId
                FROM dbo.APP_USER
                WHERE user_id = {userId}")
            .ToListAsync();
        OptionUserRow? user = userRows.Count > 0 ? userRows[0] : null;
        if (user == null)
        {
            throw new ApiException(StatusCodes.Status404NotFound, ErrorCodes.NotFound, "Staff account not found.");
        }

        List<StaffRoleResponse> activeRoles = await _staffDirectory.GetActiveRolesAsync(userId);
        List<DepartmentOption> departments = await GetDepartmentsAsync();
        // ORIGINAL LINQ (kept for reference)
        // List<string> roleCodes = await _db.Roles.AsNoTracking().OrderBy(role => role.RoleId).Select(role => role.RoleCode).ToListAsync();
        List<string> roleCodes = await _db.Database
            .SqlQuery<string>($@"SELECT role_code AS Value FROM dbo.ROLE ORDER BY role_id")
            .ToListAsync();

        RoleOptionsResponse response = new RoleOptionsResponse();
        response.UserId = user.UserId;
        response.FullName = user.FullName;
        response.IsActive = user.IsActive;
        response.ActiveRoles = activeRoles;

        foreach (string roleCode in roleCodes)
        {
            response.Options.Add(BuildOption(roleCode, user.IsActive, user.HomeDepartmentId, activeRoles, departments));
        }

        return response;
    }

    // * Grant a role after the same eligibility checks the options use
    public async Task<StaffRoleResponse> GrantRoleAsync(int actorId, GrantRoleRequest request)
    {
        string roleCode = request.RoleCode.Trim().ToUpperInvariant();
        RoleOptionsResponse options = await GetRoleOptionsAsync(request.UserId);
        RoleOptionResponse? option = options.Options.FirstOrDefault(o => o.RoleCode == roleCode);
        if (option == null)
        {
            throw new ApiException(StatusCodes.Status400BadRequest, ErrorCodes.ValidationFailed, $"Unknown role '{request.RoleCode}'. Use TEACHER, HOD, DIRECTOR or DATA_CELL.");
        }

        if (!options.IsActive)
        {
            throw new ApiException(StatusCodes.Status409Conflict, ErrorCodes.Conflict, "This account is inactive. Activate it before granting roles.");
        }

        // * Department rules: HOD needs one; DIRECTOR and DATA_CELL never have one
        if (!option.DepartmentAllowed && request.DepartmentId != null)
        {
            throw new ApiException(StatusCodes.Status400BadRequest, ErrorCodes.ValidationFailed, $"{roleCode} is not limited to a department. Leave the department empty.");
        }

        if (option.DepartmentRequired && request.DepartmentId == null)
        {
            throw new ApiException(StatusCodes.Status400BadRequest, ErrorCodes.ValidationFailed, $"Choose the department for the {roleCode} role.");
        }

        if (request.DepartmentId != null)
        {
            // ORIGINAL LINQ (kept for reference)
            // bool departmentExists = await _db.Departments.AsNoTracking().AnyAsync(d => d.DepartmentId == request.DepartmentId);
            List<bool> departmentRows = await _db.Database
                .SqlQuery<bool>($@"
                    SELECT CAST(CASE WHEN EXISTS (
                        SELECT 1 FROM dbo.DEPARTMENT WHERE department_id = {request.DepartmentId}
                    ) THEN 1 ELSE 0 END AS bit) AS Value")
                .ToListAsync();
            bool departmentExists = departmentRows[0];
            if (!departmentExists)
            {
                throw new ApiException(StatusCodes.Status400BadRequest, ErrorCodes.ValidationFailed, "Unknown department.");
            }
        }

        // ! No second open grant of the same role and department (the database also enforces this)
        bool alreadyHeld = options.ActiveRoles.Any(role => role.RoleCode == roleCode && role.DepartmentId == request.DepartmentId);
        if (alreadyHeld)
        {
            throw new ApiException(StatusCodes.Status409Conflict, ErrorCodes.Conflict, $"{options.FullName} already holds {roleCode}{(request.DepartmentId == null ? "" : " for that department")}.");
        }

        int userRoleId = await StoredProcedure.ExecuteForIdAsync(_db, "dbo.usp_GrantUserRole",
            new SqlParameter("@ActorId", SqlDbType.Int) { Value = actorId },
            new SqlParameter("@UserId", SqlDbType.Int) { Value = request.UserId },
            new SqlParameter("@RoleCode", SqlDbType.NVarChar, 40) { Value = roleCode },
            new SqlParameter("@DepartmentId", SqlDbType.Int) { Value = (object?)request.DepartmentId ?? DBNull.Value });

        _logger.LogInformation("User {ActorId} granted {RoleCode} to user {UserId} (user role {UserRoleId})", actorId, roleCode, request.UserId, userRoleId);
        List<StaffRoleResponse> roles = await _staffDirectory.GetActiveRolesAsync(request.UserId);
        return roles.First(role => role.UserRoleId == userRoleId);
    }

    // * End a role (history is kept); the procedure refuses the Director's own roles
    public async Task EndRoleAsync(int actorId, int userRoleId)
    {
        // ORIGINAL LINQ (kept for reference)
        // bool isOpen = await _db.UserRoles.AsNoTracking().AnyAsync(role => role.UserRoleId == userRoleId && role.ValidUntil == null);
        List<bool> openRows = await _db.Database
            .SqlQuery<bool>($@"
                SELECT CAST(CASE WHEN EXISTS (
                    SELECT 1 FROM dbo.USER_ROLE WHERE user_role_id = {userRoleId} AND valid_until IS NULL
                ) THEN 1 ELSE 0 END AS bit) AS Value")
            .ToListAsync();
        bool isOpen = openRows[0];
        if (!isOpen)
        {
            throw new ApiException(StatusCodes.Status404NotFound, ErrorCodes.NotFound, "Role grant not found or already ended.");
        }

        await StoredProcedure.ExecuteAsync(_db, "dbo.usp_EndUserRole",
            new SqlParameter("@ActorId", SqlDbType.Int) { Value = actorId },
            new SqlParameter("@UserRoleId", SqlDbType.Int) { Value = userRoleId });

        // ? Sessions using this role lose it on their next request (the session handler re-checks roles)
        _logger.LogInformation("User {ActorId} ended user role {UserRoleId}", actorId, userRoleId);
    }

    // * Activate or deactivate a staff account (the procedure refuses the Director's own account)
    public async Task SetStaffActiveAsync(int actorId, int userId, bool isActive)
    {
        await StoredProcedure.ExecuteAsync(_db, "dbo.usp_SetStaffActive",
            new SqlParameter("@ActorId", SqlDbType.Int) { Value = actorId },
            new SqlParameter("@UserId", SqlDbType.Int) { Value = userId },
            new SqlParameter("@IsActive", SqlDbType.Bit) { Value = isActive });

        // ! A deactivated account is signed out everywhere at once
        if (!isActive)
        {
            _sessionStore.RemoveSessionsForUser(userId);
        }

        _logger.LogInformation("User {ActorId} set user {UserId} active={IsActive}", actorId, userId, isActive);
    }

    private static RoleOptionResponse BuildOption(string roleCode, bool userIsActive, int? homeDepartmentId, List<StaffRoleResponse> activeRoles, List<DepartmentOption> departments)
    {
        RoleOptionResponse option = new RoleOptionResponse();
        option.RoleCode = roleCode;
        option.DepartmentAllowed = roleCode == RoleCodes.Teacher || roleCode == RoleCodes.Hod;
        option.DepartmentRequired = roleCode == RoleCodes.Hod;

        if (option.DepartmentAllowed)
        {
            foreach (DepartmentOption department in departments)
            {
                bool held = activeRoles.Any(role => role.RoleCode == roleCode && role.DepartmentId == department.DepartmentId);
                if (!held)
                {
                    option.AvailableDepartments.Add(department);
                }
            }

            if (homeDepartmentId != null && option.AvailableDepartments.Any(d => d.DepartmentId == homeDepartmentId))
            {
                option.SuggestedDepartmentId = homeDepartmentId;
            }
        }

        if (!userIsActive)
        {
            option.Reason = "The account is inactive. Activate it first.";
            return option;
        }

        if (roleCode == RoleCodes.Hod)
        {
            option.CanGrant = option.AvailableDepartments.Count > 0;
            option.Reason = option.CanGrant ? null : "Already HOD of every department (or no departments exist).";
        }
        else if (roleCode == RoleCodes.Teacher)
        {
            // ? TEACHER can be scoped to a department or left unscoped
            bool heldUnscoped = activeRoles.Any(role => role.RoleCode == roleCode && role.DepartmentId == null);
            option.CanGrant = option.AvailableDepartments.Count > 0 || !heldUnscoped;
            option.Reason = option.CanGrant ? null : "Already holds TEACHER for every department.";
        }
        else
        {
            bool held = activeRoles.Any(role => role.RoleCode == roleCode);
            option.CanGrant = !held;
            option.Reason = held ? $"Already holds {roleCode}." : null;
        }

        return option;
    }

    private async Task<List<DepartmentOption>> GetDepartmentsAsync()
    {
        // ORIGINAL LINQ (kept for reference)
        // return await _db.Departments.AsNoTracking()
        //     .OrderBy(d => d.DepartmentCode)
        //     .Select(d => new DepartmentOption { DepartmentId = d.DepartmentId, DepartmentCode = d.DepartmentCode, DepartmentName = d.DepartmentName })
        //     .ToListAsync();
        return await _db.Database
            .SqlQuery<DepartmentOption>($@"
                SELECT
                    department_id AS DepartmentId,
                    department_code AS DepartmentCode,
                    department_name AS DepartmentName
                FROM dbo.DEPARTMENT
                ORDER BY department_code")
            .ToListAsync();
    }

    // * The staff account fields that decide which roles can be granted
    private class OptionUserRow
    {
        public int UserId { get; set; }

        public string FullName { get; set; } = null!;

        public bool IsActive { get; set; }

        public int? HomeDepartmentId { get; set; }
    }
}
