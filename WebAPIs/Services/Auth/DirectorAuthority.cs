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
        return await _db.DirectorDelegations.AsNoTracking()
            .Where(d => d.DelegateUserId == userId && d.RevokedAt == null && d.StartsAt <= now && d.EndsAt > now
                && d.DelegateUser.IsActive
                && _db.VwActiveUserRoles.Any(r => r.UserRoleId == d.GrantorUserRoleId && r.RoleCode == RoleCodes.Director))
            .OrderByDescending(d => d.DelegationId)
            .Select(d => (int?)d.DelegationId)
            .FirstOrDefaultAsync();
    }
}
