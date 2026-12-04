namespace WebAPIs.Models;

// * One Full Paper position the setter gave to another teacher of the course (table QUESTION_ASSIGNMENT)
// ? Added by Database/002_QuestionAssignment.sql; open while QuestionId and CancelledAt are both empty.
public class QuestionAssignment
{
    public int QuestionAssignmentId { get; set; }

    public int PaperId { get; set; }

    public int AssignedToUserId { get; set; }

    public int AssignedByUserId { get; set; }

    public int SortOrder { get; set; }

    // ? Set once the assigned teacher has written the question
    public int? QuestionId { get; set; }

    public DateTime AssignedAt { get; set; }

    public DateTime? CancelledAt { get; set; }

    public virtual AppUser AssignedToUser { get; set; } = null!;
}
