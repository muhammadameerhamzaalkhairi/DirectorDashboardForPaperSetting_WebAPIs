using System.ComponentModel.DataAnnotations;
using WebAPIs.Models.Staff;

namespace WebAPIs.Models.Profiles;

// * The signed-in user's own profile (never includes the password hash)
public class ProfileResponse
{
    public int UserId { get; set; }

    public string StaffNumber { get; set; } = "";

    public string FullName { get; set; } = "";

    public string Email { get; set; } = "";

    public string? PhoneNumber { get; set; }

    public string? Designation { get; set; }

    public string? HomeDepartmentCode { get; set; }

    public bool HasPhoto { get; set; }

    // ? Relative URL of the photo endpoint; it requires sign-in like every other endpoint
    public string? PhotoUrl { get; set; }

    public List<StaffRoleResponse> ActiveRoles { get; set; } = new List<StaffRoleResponse>();
}

// * PUT /api/profile: the fields staff may change themselves
// ? Email and designation are corrected by Data Cell; roles are granted by the Director.
public class UpdateProfileRequest
{
    [Required]
    [MaxLength(200)]
    public string FullName { get; set; } = "";

    [MaxLength(30)]
    public string? PhoneNumber { get; set; }
}
