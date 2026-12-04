using System.ComponentModel.DataAnnotations;
using WebAPIs.Models.Coverage;

namespace WebAPIs.Models.Workspace;

// * Placement of a paper item
public static class Placements
{
    // ? Counts toward the paper total and appears in print
    public const string Main = "MAIN";

    // ? Alternative questions kept beside the paper
    public const string Extra = "EXTRA";

    public const string Trash = "TRASH";
}

// * One part of a question: a GROUP holds sub-parts, an ITEM carries marks, a topic and a difficulty
// ? Keys are positive numbers chosen by the client; a parent GROUP's key must be smaller than its children's.
public class QuestionPartRequest
{
    [Range(1, 1000)]
    public int Key { get; set; }

    public int? ParentKey { get; set; }

    [Required]
    [RegularExpression("^(ITEM|GROUP)$", ErrorMessage = "kind must be ITEM or GROUP.")]
    public string Kind { get; set; } = "";

    [Required]
    [MaxLength(200)]
    public string Label { get; set; } = "";

    [Required]
    [MaxLength(20000)]
    public string Text { get; set; } = "";

    public int? TopicId { get; set; }

    public decimal? Marks { get; set; }

    [RegularExpression("^(EASY|MEDIUM|HARD)$", ErrorMessage = "difficulty must be EASY, MEDIUM or HARD.")]
    public string? Difficulty { get; set; }
}

// * Maps the whole question (PartKey null) or one part to a confirmed exam CLO
public class CloMappingRequest
{
    public int? PartKey { get; set; }

    [Range(1, int.MaxValue)]
    public int ExamCloId { get; set; }
}

// * Every draft change carries the concurrency token the client last saw
public abstract class DraftChangeRequest
{
    // ? Base64 row version from the workspace; a stale value returns 409 VERSION_CONFLICT
    [Required]
    public string ExpectedRowVersion { get; set; } = "";
}

// * POST and PUT question bodies
public class SaveQuestionRequest : DraftChangeRequest
{
    [Required]
    [MaxLength(20000)]
    public string Prompt { get; set; } = "";

    [Required]
    [RegularExpression("^(EASY|MEDIUM|HARD)$", ErrorMessage = "difficulty must be EASY, MEDIUM or HARD.")]
    public string Difficulty { get; set; } = "";

    // ? New questions only: MAIN (setter) or EXTRA (any contributor). Ignored when editing.
    [RegularExpression("^(MAIN|EXTRA)$", ErrorMessage = "placement must be MAIN or EXTRA.")]
    public string Placement { get; set; } = Placements.Extra;

    [Required]
    [MinLength(1, ErrorMessage = "Add at least one part.")]
    public List<QuestionPartRequest> Parts { get; set; } = new List<QuestionPartRequest>();

    [Required]
    public List<CloMappingRequest> CloMappings { get; set; } = new List<CloMappingRequest>();

    // ? New questions only: the assigned teacher writes the question into its Full Paper position
    public int? QuestionAssignmentId { get; set; }
}

// * POST and PUT question assignment bodies (setter)
public class AssignQuestionRequest : DraftChangeRequest
{
    [Range(1, int.MaxValue, ErrorMessage = "Choose a teacher.")]
    public int TeacherUserId { get; set; }
}

public class SaveInstructionsRequest : DraftChangeRequest
{
    [MaxLength(20000)]
    public string? Instructions { get; set; }
}

public class MoveItemRequest : DraftChangeRequest
{
    [Required]
    [RegularExpression("^(MAIN|EXTRA)$", ErrorMessage = "placement must be MAIN or EXTRA.")]
    public string Placement { get; set; } = "";
}

public class ReorderItemsRequest : DraftChangeRequest
{
    [Required]
    [RegularExpression("^(MAIN|EXTRA)$", ErrorMessage = "placement must be MAIN or EXTRA.")]
    public string Placement { get; set; } = "";

    [Required]
    [MinLength(1)]
    public List<int> PaperItemIds { get; set; } = new List<int>();
}

public class ReorderAttachmentsRequest : DraftChangeRequest
{
    [Required]
    [MinLength(1)]
    public List<int> AttachmentIds { get; set; } = new List<int>();
}

public class TrashItemRequest : DraftChangeRequest
{
}

// * Result of any draft change
public class DraftChangeResponse
{
    public int PaperVersionId { get; set; }

    // ? The new concurrency token; send it with the next change
    public string RowVersion { get; set; } = "";

    public int? PaperItemId { get; set; }

    public int? QuestionVersionId { get; set; }

    public int? AttachmentId { get; set; }

    public int? QuestionAssignmentId { get; set; }
}

// ---------- Workspace ----------

// * A Full Paper position waiting for another teacher's question
public class QuestionAssignmentResponse
{
    public int QuestionAssignmentId { get; set; }

    public int SortOrder { get; set; }

    public int TeacherUserId { get; set; }

    public string TeacherName { get; set; } = "";

    // ? True when the signed-in teacher is the one asked to write it
    public bool IsMine { get; set; }
}

public class AssignableTeacherResponse
{
    public int UserId { get; set; }

    public string FullName { get; set; } = "";
}

public class WorkspacePartResponse
{
    public int QuestionPartId { get; set; }

    public int Key { get; set; }

    public int? ParentKey { get; set; }

    public string Kind { get; set; } = "";

    public string Label { get; set; } = "";

    public string Text { get; set; } = "";

    public int? TopicId { get; set; }

    public string? TopicTitle { get; set; }

    public decimal? Marks { get; set; }

    public string? Difficulty { get; set; }
}

public class WorkspaceMappingResponse
{
    public int MappingId { get; set; }

    public int? PartKey { get; set; }

    public int ExamCloId { get; set; }

    public string CloCode { get; set; } = "";
}

public class WorkspaceAttachmentResponse
{
    public int AttachmentId { get; set; }

    public int DisplayOrder { get; set; }

    public int? PartKey { get; set; }

    public string FileName { get; set; } = "";

    public string MimeType { get; set; } = "";

    // ? Authorized download URL; never a public file path
    public string Url { get; set; } = "";
}

public class WorkspaceItemResponse
{
    public int PaperItemId { get; set; }

    public string Placement { get; set; } = "";

    public int SortOrder { get; set; }

    public string? DisplayNumber { get; set; }

    public int QuestionId { get; set; }

    public int QuestionVersionId { get; set; }

    public int QuestionRevision { get; set; }

    public string Prompt { get; set; } = "";

    public string Difficulty { get; set; } = "";

    public int AuthorUserId { get; set; }

    public string AuthorName { get; set; } = "";

    // ? Marks of this question's ITEM parts
    public decimal Marks { get; set; }

    public bool CanEdit { get; set; }

    public List<WorkspacePartResponse> Parts { get; set; } = new List<WorkspacePartResponse>();

    public List<WorkspaceMappingResponse> CloMappings { get; set; } = new List<WorkspaceMappingResponse>();

    public List<WorkspaceAttachmentResponse> Attachments { get; set; } = new List<WorkspaceAttachmentResponse>();
}

public class ExamCloOption
{
    public int ExamCloId { get; set; }

    public string CloCode { get; set; } = "";

    public string CloStatement { get; set; } = "";
}

// * Everything the paper workspace screen needs for one version
public class PaperWorkspaceResponse
{
    public int PaperId { get; set; }

    public int PaperVersionId { get; set; }

    public int RevisionNumber { get; set; }

    public string PaperStatus { get; set; } = "";

    public string CourseCode { get; set; } = "";

    public string CourseTitle { get; set; } = "";

    public string ExamType { get; set; } = "";

    public string? Instructions { get; set; }

    public bool Frozen { get; set; }

    // ? False for older revisions and frozen versions
    public bool IsEditable { get; set; }

    public bool IsSetter { get; set; }

    public bool IsContributor { get; set; }

    public string RowVersion { get; set; } = "";

    public decimal RequiredMarks { get; set; }

    public int DurationMinutes { get; set; }

    // ? Sum of ITEM marks of MAIN questions
    public decimal MainMarks { get; set; }

    public int MainQuestionCount { get; set; }

    public bool MarksMatch { get; set; }

    public List<OutlineTopicResponse> CommonTopics { get; set; } = new List<OutlineTopicResponse>();

    public List<ExamCloOption> ExamClos { get; set; } = new List<ExamCloOption>();

    public List<WorkspaceItemResponse> MainItems { get; set; } = new List<WorkspaceItemResponse>();

    public List<WorkspaceItemResponse> ExtraItems { get; set; } = new List<WorkspaceItemResponse>();

    public int TrashCount { get; set; }

    // ? False until Database/002_QuestionAssignment.sql has been run on this database
    public bool AssignmentsAvailable { get; set; }

    public List<QuestionAssignmentResponse> Assignments { get; set; } = new List<QuestionAssignmentResponse>();

    // ? Filled for the setter of an editable draft: the other teachers of the course
    public List<AssignableTeacherResponse> AssignableTeachers { get; set; } = new List<AssignableTeacherResponse>();
}

public class TrashItemResponse
{
    public int PaperItemId { get; set; }

    public string Prompt { get; set; } = "";

    public string OriginalPlacement { get; set; } = "";

    public DateTime RemovedAtUtc { get; set; }

    public string RemovedBy { get; set; } = "";
}

public class PaperVersionListItem
{
    public int PaperVersionId { get; set; }

    public int RevisionNumber { get; set; }

    public bool Frozen { get; set; }

    public string RevisionReason { get; set; } = "";

    public DateTime CreatedAtUtc { get; set; }

    public string CreatedBy { get; set; } = "";

    public int? BasedOnVersionId { get; set; }

    public int MainQuestionCount { get; set; }

    public decimal MainMarks { get; set; }
}

public class QuestionRevisionResponse
{
    public int QuestionVersionId { get; set; }

    public int RevisionNumber { get; set; }

    public string Prompt { get; set; } = "";

    public string Difficulty { get; set; } = "";

    public DateTime CreatedAtUtc { get; set; }

    public string CreatedBy { get; set; } = "";
}
