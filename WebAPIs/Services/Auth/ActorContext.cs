using System.Security.Claims;
using WebAPIs.Errors;
using WebAPIs.Models.Auth;

namespace WebAPIs.Services.Auth;

// * Who is acting and in which active role (from the session claims)
// ? DepartmentId is the active role's department; for an HOD it limits which courses they may plan.
public class ActorContext
{
    public int UserId { get; set; }

    public string RoleCode { get; set; } = "";

    public int? DepartmentId { get; set; }

    public bool IsRole(string roleCode)
    {
        return RoleCode == roleCode;
    }

    public static ActorContext From(ClaimsPrincipal user)
    {
        ActorContext actor = new ActorContext();
        actor.UserId = CurrentUser.GetUserId(user);

        string? roleCode = user.FindFirstValue(ClaimTypes.Role);
        if (string.IsNullOrEmpty(roleCode))
        {
            throw new ApiException(StatusCodes.Status403Forbidden, ErrorCodes.NoActiveRole, "Your session has no active role. Switch to an active role first.");
        }

        actor.RoleCode = roleCode;
        if (int.TryParse(user.FindFirstValue(SessionClaimTypes.DepartmentId), out int departmentId))
        {
            actor.DepartmentId = departmentId;
        }

        return actor;
    }
}
