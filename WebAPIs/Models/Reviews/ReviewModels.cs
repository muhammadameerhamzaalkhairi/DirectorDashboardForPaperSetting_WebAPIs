using System.ComponentModel.DataAnnotations;
using WebAPIs.Models.Workspace;

namespace WebAPIs.Models.Reviews;

// ---------- Pre-submit checklist ----------

public class ChecklistItemResponse
{
    public string Key { get; set; } = "";

    public string Label { get; set; } = "";

    public bool Passed { get; set; }

    public List<string> Details { get; set; } = new List<string>();
}

// * One checklist for total marks, common-topic coverage and CLO checks (plus deadline and draft state)
public class SubmissionChecklistResponse
{
    public int PaperVersionId { get; set; }

    public bool CanSubmit { get; set; }

    public string? DueAtLocal { get; set; }

    public List<ChecklistItemResponse> Items { get; set; } = new List<ChecklistItemResponse>();
}

public class SubmitPaperRequest : DraftChangeRequest
{
}

public class SubmissionResultResponse
{
    public int SubmissionId { get; set; }

    public int PaperId { get; set; }

    public int PaperVersionId { get; set; }

    public int RevisionNumber { get; set; }

    public string PaperStatus { get; set; } = "";
}

// ---------- CLO alignment checks ----------

public class CloCheckResponse
{
    public int MappingId { get; set; }

    public int PaperItemId { get; set; }

    public string Placement { get; set; } = "";

    public int QuestionNumber { get; set; }

    public string QuestionText { get; set; } = "";

    // ? Null when the CLO is mapped to the whole question
    public string? PartLabel { get; set; }

    public string? PartText { get; set; }

    public string CloCode { get; set; } = "";

    public string CloStatement { get; set; } = "";

    // ? Latest check: ALIGNED, NOT_ALIGNED, NEEDS_REVIEW, or null when never checked
    public string? Status { get; set; }

    public string? Explanation { get; set; }

    public string? CheckedBy { get; set; }

    public DateTime? CheckedAtUtc { get; set; }
}

public class RecordCloCheckRequest
{
    [Required]
    [RegularExpression("^(ALIGNED|NOT_ALIGNED|NEEDS_REVIEW)$", ErrorMessage = "status must be ALIGNED, NOT_ALIGNED or NEEDS_REVIEW.")]
    public string Status { get; set; } = "";

    [Required]
    [MaxLength(2000)]
    public string Explanation { get; set; } = "";
}

// ---------- Reviews ----------

public class ReviewQueueItem
{
    public int PaperId { get; set; }

    public int SubmissionId { get; set; }

    public int PaperVersionId { get; set; }

    public int RevisionNumber { get; set; }

    public string CourseCode { get; set; } = "";

    public string CourseTitle { get; set; } = "";

    public string ExamType { get; set; } = "";

    public string PaperStatus { get; set; } = "";

    public string SetterName { get; set; } = "";

    public DateTime SubmittedAtUtc { get; set; }
}

public class ReviewRecordResponse
{
    public int ReviewId { get; set; }

    public string Stage { get; set; } = "";

    public string Decision { get; set; } = "";

    public string? Feedback { get; set; }

    public int ReviewedVersionId { get; set; }

    public int ReviewedRevisionNumber { get; set; }

    public string ReviewerName { get; set; } = "";

    // ? Set when an Acting Director made the decision
    public int? DelegationId { get; set; }

    public DateTime ReviewedAtUtc { get; set; }
}

public class ReviewVersionResponse
{
    public int PaperVersionId { get; set; }

    public int RevisionNumber { get; set; }

    public string CreatedBy { get; set; } = "";

    public string RevisionReason { get; set; } = "";

    public DateTime CreatedAtUtc { get; set; }
}

public class SubmissionDetailResponse
{
    public int SubmissionId { get; set; }

    public int SubmissionNumber { get; set; }

    public int PaperId { get; set; }

    public string PaperStatus { get; set; } = "";

    public string CourseCode { get; set; } = "";

    public string ExamType { get; set; } = "";

    public DateTime SubmittedAtUtc { get; set; }

    public string SubmittedBy { get; set; } = "";

    // ? The submitted revision and any Director-edited revisions, oldest first; the last one is reviewed
    public List<ReviewVersionResponse> Versions { get; set; } = new List<ReviewVersionResponse>();

    public int LatestReviewVersionId { get; set; }

    public List<ReviewRecordResponse> Reviews { get; set; } = new List<ReviewRecordResponse>();
}

// * POST /api/submissions/{submissionId}/reviews
public class ReviewDecisionRequest
{
    [Required]
    [RegularExpression("^(HOD|DIRECTOR)$", ErrorMessage = "stage must be HOD or DIRECTOR.")]
    public string Stage { get; set; } = "";

    [Required]
    [RegularExpression("^(APPROVED|CHANGES_REQUESTED)$", ErrorMessage = "decision must be APPROVED or CHANGES_REQUESTED.")]
    public string Decision { get; set; } = "";

    [MaxLength(4000)]
    public string? Feedback { get; set; }

    // ? The exact revision being decided; defaults to the latest revision of the submission
    public int? ReviewedVersionId { get; set; }
}

// ---------- Question feedback ----------

public class QuestionReviewStatusItem
{
    public int PaperItemId { get; set; }

    public int QuestionNumber { get; set; }

    public string Placement { get; set; } = "";

    // ? When this reviewer first opened the question on this revision (null = not viewed)
    public DateTime? ViewedAtUtc { get; set; }

    public int OpenFeedback { get; set; }

    public int ResolvedFeedback { get; set; }
}

public class CommentResponse
{
    public int CommentId { get; set; }

    public int? PaperItemId { get; set; }

    public int? ParentCommentId { get; set; }

    public string TargetType { get; set; } = "";

    public string Text { get; set; } = "";

    public int AuthorUserId { get; set; }

    public string AuthorName { get; set; } = "";

    public DateTime CreatedAtUtc { get; set; }

    public DateTime? ResolvedAtUtc { get; set; }

    public List<CommentResponse> Replies { get; set; } = new List<CommentResponse>();
}

public class AddCommentRequest
{
    [Required]
    [MaxLength(4000)]
    public string Text { get; set; } = "";

    // ? Null for feedback on the whole paper
    public int? PaperItemId { get; set; }

    // ? Set for a reply; replies stay on the parent's question
    public int? ParentCommentId { get; set; }
}

// * PUT /api/submissions/{submissionId}/versions/{versionId}/questions/{paperItemId}: Director edit
public class DirectorEditRequest : SaveQuestionRequest
{
    [Required]
    [MaxLength(500)]
    public string EditReason { get; set; } = "";
}

// ---------- Deadlines ----------

public class ExtendDeadlineRequest
{
    [Required]
    public DateTimeOffset? NewDueAt { get; set; }

    [Required]
    [MaxLength(500)]
    public string Reason { get; set; } = "";
}

public class DeadlineChangeResponse
{
    public int ExtensionId { get; set; }

    public DateTime PreviousDueAtUtc { get; set; }

    public DateTime NewDueAtUtc { get; set; }

    public string PreviousDueAtLocal { get; set; } = "";

    public string NewDueAtLocal { get; set; } = "";

    public string Reason { get; set; } = "";

    public string ChangedBy { get; set; } = "";

    public int? DelegationId { get; set; }

    public DateTime ChangedAtUtc { get; set; }
}
