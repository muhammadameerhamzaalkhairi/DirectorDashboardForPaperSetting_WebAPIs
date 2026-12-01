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
        var query = _db.AppUsers.AsNoTracking().AsQueryable();
        if (!includeInactive)
        {
            query = query.Where(user => user.IsActive);
        }

        string text = (search ?? "").Trim();
        if (text.Length > 0)
        {
            query = query.Where(user => user.FullName.Contains(text) || user.StaffNumber.Contains(text) || user.Email.Contains(text));
        }

        // ! Only display columns are selected; the password hash is never read
        var people = await query
            .OrderBy(user => user.FullName)
            .Select(user => new
            {
                user.UserId,
                user.StaffNumber,
                user.FullName,
                user.Email,
                user.Designation,
                DepartmentCode = user.HomeDepartment == null ? null : user.HomeDepartment.DepartmentCode,
                user.IsActive,
                HasPhoto = user.ProfilePhotoFileAssetId != null
            })
            .ToListAsync();

        Dictionary<int, List<StaffRoleResponse>> rolesByUser = await GetActiveRolesByUserAsync();
        List<StaffSummaryResponse> staff = new List<StaffSummaryResponse>();
        foreach (var person in people)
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
        var rows = await (
            from role in _db.VwActiveUserRoles.AsNoTracking()
            join department in _db.Departments.AsNoTracking() on role.DepartmentId equals (int?)department.DepartmentId into departments
            from department in departments.DefaultIfEmpty()
            where onlyUserId == null || role.UserId == onlyUserId
            orderby role.UserRoleId
            select new { role.UserId, role.UserRoleId, role.RoleCode, role.DepartmentId, DepartmentCode = department == null ? null : department.DepartmentCode }
        ).ToListAsync();

        Dictionary<int, List<StaffRoleResponse>> rolesByUser = new Dictionary<int, List<StaffRoleResponse>>();
        foreach (var row in rows)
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
        bool exists = await _db.AppUsers.AsNoTracking().AnyAsync(user => user.UserId == userId);
        if (!exists)
        {
            throw new ApiException(StatusCodes.Status404NotFound, ErrorCodes.NotFound, "Staff account not found.");
        }

        // ! Email is the sign-in name, so it must stay unique
        string email = request.Email.Trim();
        bool emailTaken = await _db.AppUsers.AsNoTracking().AnyAsync(user => user.Email == email && user.UserId != userId);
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
}
