namespace WebAPIs.Models.Director;

// * One active role grant shown on the Director's role management screen
public class RoleGrantResponse
{
    public int UserRoleId { get; set; }

    public int UserId { get; set; }

    public string StaffNumber { get; set; } = "";

    public string FullName { get; set; } = "";

    public string RoleCode { get; set; } = "";

    public int? DepartmentId { get; set; }
}
