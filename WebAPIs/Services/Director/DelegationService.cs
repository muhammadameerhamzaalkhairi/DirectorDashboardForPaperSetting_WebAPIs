using System.Data;
using System.Globalization;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using WebAPIs.Data;
using WebAPIs.Errors;
using WebAPIs.Models.Staff;
using WebAPIs.Services.Common;

namespace WebAPIs.Services.Director;

// * Temporary Acting Director authority granted by the Director
// ? Grant and revoke use dbo.usp_GrantDirectorDelegation and dbo.usp_RevokeDirectorDelegation.
// ? Using the authority (approving papers) is checked by dbo.usp_RequireDirectorAuthority in the review steps.
public class DelegationService
{
    private readonly BiitDbContext _db;
    private readonly AppTimeZone _timeZone;
    private readonly ILogger<DelegationService> _logger;

    public DelegationService(BiitDbContext db, AppTimeZone timeZone, ILogger<DelegationService> logger)
    {
        _db = db;
        _timeZone = timeZone;
        _logger = logger;
    }

    // * Director sees every delegation; anyone else sees only their own (same rule as dbo.usp_GetDelegations)
    public async Task<List<DelegationResponse>> GetDelegationsAsync(int actorId, bool actorIsDirector)
    {
        // ORIGINAL LINQ (kept for reference)
        // var query = _db.DirectorDelegations.AsNoTracking().AsQueryable();
        // if (!actorIsDirector)
        // {
        //     query = query.Where(d => d.DelegateUserId == actorId);
        // }
        //
        // var rows = await query
        //     .OrderByDescending(d => d.DelegationId)
        //     .Select(d => new { d.DelegationId, d.DelegateUserId, d.DelegateUser.FullName, d.StartsAt, d.EndsAt, d.Reason, d.RevokedAt })
        //     .ToListAsync();
        List<DelegationRow> rows = await _db.Database
            .SqlQuery<DelegationRow>($@"
                SELECT
                    d.delegation_id AS DelegationId,
                    d.delegate_user_id AS DelegateUserId,
                    u.full_name AS FullName,
                    d.starts_at AS StartsAt,
                    d.ends_at AS EndsAt,
                    d.reason AS Reason,
                    d.revoked_at AS RevokedAt
                FROM dbo.DIRECTOR_DELEGATION AS d
                INNER JOIN dbo.APP_USER AS u ON u.user_id = d.delegate_user_id
                WHERE ({actorIsDirector} = 1 OR d.delegate_user_id = {actorId})
                ORDER BY d.delegation_id DESC")
            .ToListAsync();

        DateTime now = DateTime.UtcNow;
        List<DelegationResponse> delegations = new List<DelegationResponse>();
        foreach (DelegationRow row in rows)
        {
            DelegationResponse delegation = new DelegationResponse();
            delegation.DelegationId = row.DelegationId;
            delegation.DelegateUserId = row.DelegateUserId;
            delegation.DelegateName = row.FullName;
            delegation.StartsAtUtc = DateTime.SpecifyKind(row.StartsAt, DateTimeKind.Utc);
            delegation.EndsAtUtc = DateTime.SpecifyKind(row.EndsAt, DateTimeKind.Utc);
            delegation.StartsAtLocal = _timeZone.FromUtc(row.StartsAt).ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
            delegation.EndsAtLocal = _timeZone.FromUtc(row.EndsAt).ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
            delegation.Reason = row.Reason;
            delegation.RevokedAtUtc = row.RevokedAt == null ? null : DateTime.SpecifyKind(row.RevokedAt.Value, DateTimeKind.Utc);

            // ? Same status rule as dbo.usp_GetDelegations
            if (row.RevokedAt != null)
            {
                delegation.Status = "REVOKED";
            }
            else if (row.EndsAt <= now)
            {
                delegation.Status = "EXPIRED";
            }
            else if (row.StartsAt > now)
            {
                delegation.Status = "SCHEDULED";
            }
            else
            {
                delegation.Status = "ACTIVE";
            }

            delegations.Add(delegation);
        }

        return delegations;
    }

    public async Task<DelegationResponse> GrantAsync(int actorId, GrantDelegationRequest request)
    {
        DateTime startsAtUtc = request.StartsAt!.Value.UtcDateTime;
        DateTime endsAtUtc = request.EndsAt!.Value.UtcDateTime;

        // * Checks with readable messages before the procedure's own check
        if (request.DelegateUserId == actorId)
        {
            throw new ApiException(StatusCodes.Status400BadRequest, ErrorCodes.ValidationFailed, "Choose another faculty member; you cannot delegate to yourself.");
        }

        if (endsAtUtc <= startsAtUtc)
        {
            throw new ApiException(StatusCodes.Status400BadRequest, ErrorCodes.ValidationFailed, "The delegation must end after it starts.");
        }

        if (endsAtUtc <= DateTime.UtcNow)
        {
            throw new ApiException(StatusCodes.Status400BadRequest, ErrorCodes.ValidationFailed, "The delegation must end in the future.");
        }

        // ! Only active faculty (TEACHER or HOD) can act as Director
        // ORIGINAL LINQ (kept for reference)
        // bool isFaculty = await _db.VwActiveUserRoles.AsNoTracking()
        //     .AnyAsync(role => role.UserId == request.DelegateUserId && (role.RoleCode == "TEACHER" || role.RoleCode == "HOD"));
        List<bool> facultyRows = await _db.Database
            .SqlQuery<bool>($@"
                SELECT CAST(CASE WHEN EXISTS (
                    SELECT 1 FROM dbo.vw_ActiveUserRole
                    WHERE user_id = {request.DelegateUserId} AND role_code IN (N'TEACHER', N'HOD')
                ) THEN 1 ELSE 0 END AS bit) AS Value")
            .ToListAsync();
        bool isFaculty = facultyRows[0];
        if (!isFaculty)
        {
            throw new ApiException(StatusCodes.Status400BadRequest, ErrorCodes.ValidationFailed, "Acting Director authority can only be given to active faculty (TEACHER or HOD).");
        }

        // ? Whole seconds, matching the datetime2(0) columns
        int delegationId = await StoredProcedure.ExecuteForIdAsync(_db, "dbo.usp_GrantDirectorDelegation",
            new SqlParameter("@ActorId", SqlDbType.Int) { Value = actorId },
            new SqlParameter("@DelegateId", SqlDbType.Int) { Value = request.DelegateUserId },
            new SqlParameter("@StartsAt", SqlDbType.DateTime2) { Value = TrimToSeconds(startsAtUtc) },
            new SqlParameter("@EndsAt", SqlDbType.DateTime2) { Value = TrimToSeconds(endsAtUtc) },
            new SqlParameter("@Reason", SqlDbType.NVarChar, 500) { Value = string.IsNullOrWhiteSpace(request.Reason) ? DBNull.Value : request.Reason.Trim() });

        _logger.LogInformation("User {ActorId} delegated Director authority to user {DelegateId} (delegation {DelegationId})", actorId, request.DelegateUserId, delegationId);
        List<DelegationResponse> all = await GetDelegationsAsync(actorId, true);
        return all.First(d => d.DelegationId == delegationId);
    }

    public async Task RevokeAsync(int actorId, int delegationId)
    {
        // ORIGINAL LINQ (kept for reference)
        // bool isOpen = await _db.DirectorDelegations.AsNoTracking().AnyAsync(d => d.DelegationId == delegationId && d.RevokedAt == null);
        List<bool> openRows = await _db.Database
            .SqlQuery<bool>($@"
                SELECT CAST(CASE WHEN EXISTS (
                    SELECT 1 FROM dbo.DIRECTOR_DELEGATION
                    WHERE delegation_id = {delegationId} AND revoked_at IS NULL
                ) THEN 1 ELSE 0 END AS bit) AS Value")
            .ToListAsync();
        bool isOpen = openRows[0];
        if (!isOpen)
        {
            throw new ApiException(StatusCodes.Status404NotFound, ErrorCodes.NotFound, "Delegation not found or already revoked.");
        }

        await StoredProcedure.ExecuteAsync(_db, "dbo.usp_RevokeDirectorDelegation",
            new SqlParameter("@ActorId", SqlDbType.Int) { Value = actorId },
            new SqlParameter("@DelegationId", SqlDbType.Int) { Value = delegationId });
        _logger.LogInformation("User {ActorId} revoked delegation {DelegationId}", actorId, delegationId);
    }

    private static DateTime TrimToSeconds(DateTime value)
    {
        return new DateTime(value.Ticks - value.Ticks % TimeSpan.TicksPerSecond, DateTimeKind.Utc);
    }

    // * One delegation with the delegate's name
    private class DelegationRow
    {
        public int DelegationId { get; set; }

        public int DelegateUserId { get; set; }

        public string FullName { get; set; } = null!;

        public DateTime StartsAt { get; set; }

        public DateTime EndsAt { get; set; }

        public string? Reason { get; set; }

        public DateTime? RevokedAt { get; set; }
    }
}
