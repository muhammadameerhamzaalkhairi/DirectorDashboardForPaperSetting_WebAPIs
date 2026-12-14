using System.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using WebAPIs.Data;
using WebAPIs.Errors;
using WebAPIs.Models.Staff;
using WebAPIs.Services.Common;

namespace WebAPIs.Services.Staff;

// * Staff lists and Data Cell's corrections to staff details
public class StaffDirectoryService
{
    private readonly BiitDbContext _db;
    private readonly ILogger<StaffDirectoryService> _logger;

    public StaffDirectoryService(BiitDbContext db, ILogger<StaffDirectoryService> logger)
    {
        _db = db;
        _logger = logger;
    }

    // * Staff with their active roles; search matches name, staff number or email
    public async Task<List<StaffSummaryResponse>> GetStaffAsync(string? search, bool includeInactive)
    {
        // ORIGINAL LINQ (kept for reference)
        // var query = _db.AppUsers.AsNoTracking().AsQueryable();
        // if (!includeInactive)
        // {
        //     query = query.Where(user => user.IsActive);
        // }
        //
        // string text = (search ?? "").Trim();
        // if (text.Length > 0)
        // {
        //     query = query.Where(user => user.FullName.Contains(text) || user.StaffNumber.Contains(text) || user.Email.Contains(text));
        // }
        //
        // // ! Only display columns are selected; the password hash is never read
        // var people = await query
        //     .OrderBy(user => user.FullName)
        //     .Select(user => new
        //     {
        //         user.UserId,
        //         user.StaffNumber,
        //         user.FullName,
        //         user.Email,
        //         user.Designation,
        //         DepartmentCode = user.HomeDepartment == null ? null : user.HomeDepartment.DepartmentCode,
        //         user.IsActive,
        //         HasPhoto = user.ProfilePhotoFileAssetId != null
        //     })
        //     .ToListAsync();

        string text = (search ?? "").Trim();
        bool hasSearch = text.Length > 0;

        // * "Contains" search: %text%, with LIKE's special characters treated as ordinary characters
        string pattern = "%" + EscapeForLike(text) + "%";

        // ! Only display columns are selected; the password hash is never read
        List<StaffRow> people = await _db.Database
            .SqlQuery<StaffRow>($@"
                SELECT
                    u.user_id AS UserId,
                    u.staff_number AS StaffNumber,
                    u.full_name AS FullName,
                    u.email AS Email,
                    u.designation AS Designation,
                    d.department_code AS DepartmentCode,
                    u.is_active AS IsActive,
                    CAST(CASE WHEN u.profile_photo_file_asset_id IS NULL THEN 0 ELSE 1 END AS bit) AS HasPhoto
                FROM dbo.APP_USER AS u
                LEFT JOIN dbo.DEPARTMENT AS d ON d.department_id = u.home_department_id
                WHERE ({includeInactive} = 1 OR u.is_active = 1)
                    AND ({hasSearch} = 0
                        OR u.full_name LIKE {pattern} ESCAPE N'\'
                        OR u.staff_number LIKE {pattern} ESCAPE N'\'
                        OR u.email LIKE {pattern} ESCAPE N'\')
                ORDER BY u.full_name")
            .ToListAsync();

        Dictionary<int, List<StaffRoleResponse>> rolesByUser = await GetActiveRolesByUserAsync();
        List<StaffSummaryResponse> staff = new List<StaffSummaryResponse>();
        foreach (StaffRow person in people)
        {
            StaffSummaryResponse summary = new StaffSummaryResponse();
            summary.UserId = person.UserId;
            summary.StaffNumber = person.StaffNumber;
            summary.FullName = person.FullName;
            summary.Email = person.Email;
            summary.Designation = person.Designation;
            summary.HomeDepartmentCode = person.DepartmentCode;
            summary.IsActive = person.IsActive;
            summary.HasPhoto = person.HasPhoto;
            summary.ActiveRoles = rolesByUser.TryGetValue(person.UserId, out List<StaffRoleResponse>? roles) ? roles : new List<StaffRoleResponse>();
            staff.Add(summary);
        }

        return staff;
    }

    // * Active roles of one user (vw_ActiveUserRole), with department codes
    public async Task<List<StaffRoleResponse>> GetActiveRolesAsync(int userId)
    {
        Dictionary<int, List<StaffRoleResponse>> rolesByUser = await GetActiveRolesByUserAsync(userId);
        return rolesByUser.TryGetValue(userId, out List<StaffRoleResponse>? roles) ? roles : new List<StaffRoleResponse>();
    }

    private async Task<Dictionary<int, List<StaffRoleResponse>>> GetActiveRolesByUserAsync(int? onlyUserId = null)
    {
        // ORIGINAL LINQ (kept for reference)
        // var rows = await (
        //     from role in _db.VwActiveUserRoles.AsNoTracking()
        //     join department in _db.Departments.AsNoTracking() on role.DepartmentId equals (int?)department.DepartmentId into departments
        //     from department in departments.DefaultIfEmpty()
        //     where onlyUserId == null || role.UserId == onlyUserId
        //     orderby role.UserRoleId
        //     select new { role.UserId, role.UserRoleId, role.RoleCode, role.DepartmentId, DepartmentCode = department == null ? null : department.DepartmentCode }
        // ).ToListAsync();
        bool allUsers = onlyUserId == null;
        int userId = onlyUserId ?? 0;
        List<StaffRoleRow> rows = await _db.Database
            .SqlQuery<StaffRoleRow>($@"
                SELECT
                    r.user_id AS UserId,
                    r.user_role_id AS UserRoleId,
                    r.role_code AS RoleCode,
                    r.department_id AS DepartmentId,
                    d.department_code AS DepartmentCode
                FROM dbo.vw_ActiveUserRole AS r
                LEFT JOIN dbo.DEPARTMENT AS d ON d.department_id = r.department_id
                WHERE ({allUsers} = 1 OR r.user_id = {userId})
                ORDER BY r.user_role_id")
            .ToListAsync();

        Dictionary<int, List<StaffRoleResponse>> rolesByUser = new Dictionary<int, List<StaffRoleResponse>>();
        foreach (StaffRoleRow row in rows)
        {
            if (!rolesByUser.ContainsKey(row.UserId))
            {
                rolesByUser[row.UserId] = new List<StaffRoleResponse>();
            }

            rolesByUser[row.UserId].Add(new StaffRoleResponse
            {
                UserRoleId = row.UserRoleId,
                RoleCode = row.RoleCode,
                DepartmentId = row.DepartmentId,
                DepartmentCode = row.DepartmentCode
            });
        }

        return rolesByUser;
    }

    // * Data Cell corrects imported details through dbo.usp_UpdateStaffDetails (no roles, no passwords)
    public async Task<StaffSummaryResponse> UpdateDetailsAsync(int actorId, int userId, UpdateStaffDetailsRequest request)
    {
        // ORIGINAL LINQ (kept for reference)
        // bool exists = await _db.AppUsers.AsNoTracking().AnyAsync(user => user.UserId == userId);
        List<bool> existsRows = await _db.Database
            .SqlQuery<bool>($@"
                SELECT CAST(CASE WHEN EXISTS (
                    SELECT 1 FROM dbo.APP_USER WHERE user_id = {userId}
                ) THEN 1 ELSE 0 END AS bit) AS Value")
            .ToListAsync();
        bool exists = existsRows[0];
        if (!exists)
        {
            throw new ApiException(StatusCodes.Status404NotFound, ErrorCodes.NotFound, "Staff account not found.");
        }

        // ! Email is the sign-in name, so it must stay unique
        string email = request.Email.Trim();
        // ORIGINAL LINQ (kept for reference)
        // bool emailTaken = await _db.AppUsers.AsNoTracking().AnyAsync(user => user.Email == email && user.UserId != userId);
        List<bool> emailRows = await _db.Database
            .SqlQuery<bool>($@"
                SELECT CAST(CASE WHEN EXISTS (
                    SELECT 1 FROM dbo.APP_USER WHERE email = {email} AND user_id <> {userId}
                ) THEN 1 ELSE 0 END AS bit) AS Value")
            .ToListAsync();
        bool emailTaken = emailRows[0];
        if (emailTaken)
        {
            throw new ApiException(StatusCodes.Status409Conflict, ErrorCodes.Conflict, $"{email} is already used by another staff account.");
        }

        await StoredProcedure.ExecuteAsync(_db, "dbo.usp_UpdateStaffDetails",
            new SqlParameter("@ActorId", SqlDbType.Int) { Value = actorId },
            new SqlParameter("@UserId", SqlDbType.Int) { Value = userId },
            new SqlParameter("@FullName", SqlDbType.NVarChar, 200) { Value = request.FullName.Trim() },
            new SqlParameter("@Email", SqlDbType.NVarChar, 256) { Value = email },
            new SqlParameter("@Designation", SqlDbType.NVarChar, 100) { Value = NullIfBlank(request.Designation) },
            new SqlParameter("@Phone", SqlDbType.NVarChar, 30) { Value = NullIfBlank(request.PhoneNumber) });

        _logger.LogInformation("User {ActorId} corrected staff details of user {UserId}", actorId, userId);
        List<StaffSummaryResponse> updated = await GetStaffAsync(null, true);
        return updated.First(person => person.UserId == userId);
    }

    private static object NullIfBlank(string? value)
    {
        string text = (value ?? "").Trim();
        return text.Length == 0 ? DBNull.Value : text;
    }

    // * Make %, _, [ and \ match themselves inside LIKE ... ESCAPE N'\'
    private static string EscapeForLike(string text)
    {
        return text.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_").Replace("[", "\\[");
    }

    // * One row of the staff list
    private class StaffRow
    {
        public int UserId { get; set; }

        public string StaffNumber { get; set; } = null!;

        public string FullName { get; set; } = null!;

        public string Email { get; set; } = null!;

        public string? Designation { get; set; }

        public string? DepartmentCode { get; set; }

        public bool IsActive { get; set; }

        public bool HasPhoto { get; set; }
    }

    // * One active role of one user
    private class StaffRoleRow
    {
        public int UserId { get; set; }

        public int UserRoleId { get; set; }

        public string RoleCode { get; set; } = null!;

        public int? DepartmentId { get; set; }

        public string? DepartmentCode { get; set; }
    }
}
