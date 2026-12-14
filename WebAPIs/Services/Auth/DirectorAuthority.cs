using Microsoft.EntityFrameworkCore;
using WebAPIs.Data;
using WebAPIs.Errors;
using WebAPIs.Models.Auth;

namespace WebAPIs.Services.Auth;

// * Who may act as the Director: the active DIRECTOR role, or an active Acting Director delegation
// ? The procedures (usp_RequireDirectorAuthority) take the delegation id for an Acting Director and null for the Director.
public class DirectorAuthority
{
    private readonly BiitDbContext _db;

    public DirectorAuthority(BiitDbContext db)
    {
        _db = db;
    }

    // * Null when the actor is the Director; the delegation id when acting; otherwise 403
    public async Task<int?> RequireAsync(ActorContext actor)
    {
        if (actor.IsRole(RoleCodes.Director))
        {
            return null;
        }

        int? delegationId = await FindActiveDelegationAsync(actor.UserId);
        if (delegationId == null)
        {
            throw new ApiException(StatusCodes.Status403Forbidden, ErrorCodes.Forbidden, "Only the Director or an active Acting Director can do this.");
        }

        return delegationId;
    }

    public async Task<bool> HasAuthorityAsync(ActorContext actor)
    {
        return actor.IsRole(RoleCodes.Director) || await FindActiveDelegationAsync(actor.UserId) != null;
    }

    // ? Same rule as usp_RequireDirectorAuthority: not revoked, inside its window, granted by an active Director
    private async Task<int?> FindActiveDelegationAsync(int userId)
    {
        DateTime now = DateTime.UtcNow;
        // ORIGINAL LINQ (kept for reference)
        // return await _db.DirectorDelegations.AsNoTracking()
        //     .Where(d => d.DelegateUserId == userId && d.RevokedAt == null && d.StartsAt <= now && d.EndsAt > now
        //         && d.DelegateUser.IsActive
        //         && _db.VwActiveUserRoles.Any(r => r.UserRoleId == d.GrantorUserRoleId && r.RoleCode == RoleCodes.Director))
        //     .OrderByDescending(d => d.DelegationId)
        //     .Select(d => (int?)d.DelegationId)
        //     .FirstOrDefaultAsync();
        List<int> delegationIds = await _db.Database
            .SqlQuery<int>($@"
                SELECT TOP (1) d.delegation_id AS Value
                FROM dbo.DIRECTOR_DELEGATION AS d
                INNER JOIN dbo.APP_USER AS u ON u.user_id = d.delegate_user_id
                WHERE d.delegate_user_id = {userId}
                    AND d.revoked_at IS NULL
                    AND d.starts_at <= {now}
                    AND d.ends_at > {now}
                    AND u.is_active = 1
                    AND EXISTS (
                        SELECT 1
                        FROM dbo.vw_ActiveUserRole AS r
                        WHERE r.user_role_id = d.grantor_user_role_id AND r.role_code = {RoleCodes.Director})
                ORDER BY d.delegation_id DESC")
            .ToListAsync();

        // * No row means this user holds no active delegation
        if (delegationIds.Count == 0)
        {
            return null;
        }

        return delegationIds[0];
    }
}
