using System.ComponentModel.DataAnnotations;

namespace WebAPIs.Models.Coverage;

// * Coverage status values stored in TOPIC_COVERAGE.coverage_status
public static class CoverageStatus
{
    public const string Covered = "COVERED";
    public const string InProgress = "IN_PROGRESS";
    public const string NotStarted = "NOT_STARTED";
}

// * A topic of the course outline
public class OutlineTopicResponse
{
    public int TopicId { get; set; }

    public string TopicTitle { get; set; } = "";

    public int? ParentTopicId { get; set; }

    public int? WeekNumber { get; set; }

    public int SortOrder { get; set; }
}

public class TopicStatusItem
{
    [Range(1, int.MaxValue)]
    public int TopicId { get; set; }

    [Required]
    [RegularExpression("^(COVERED|IN_PROGRESS|NOT_STARTED)$", ErrorMessage = "status must be COVERED, IN_PROGRESS or NOT_STARTED.")]
    public string Status { get; set; } = "";
}

// * PUT /api/teacher/course-exams/{examId}/coverage/{teachingAssignmentId}
// ? The full list for one section; topics left out are NOT_STARTED. Submit=true with an empty list means "no topics covered".
public class SaveCoverageRequest
{
    [Required]
    public List<TopicStatusItem> Topics { get; set; } = new List<TopicStatusItem>();

    public bool Submit { get; set; }
}

// * One of the teacher's own sections and what they recorded for it
public class MySectionCoverageResponse
{
    public int TeachingAssignmentId { get; set; }

    public string SectionName { get; set; } = "";

    // ? DRAFT until the teacher submits; only SUBMITTED coverage counts toward common topics
    public string SubmissionStatus { get; set; } = "DRAFT";

    public DateTime? SubmittedAtUtc { get; set; }

    public List<TopicStatusItem> Topics { get; set; } = new List<TopicStatusItem>();
}

public class TeacherCoverageResponse
{
    public int CourseExamId { get; set; }

    public string CourseCode { get; set; } = "";

    public string ExamType { get; set; } = "";

    public bool ScopeLocked { get; set; }

    public List<OutlineTopicResponse> Topics { get; set; } = new List<OutlineTopicResponse>();

    public List<MySectionCoverageResponse> MySections { get; set; } = new List<MySectionCoverageResponse>();
}

// * One required section in the coverage matrix
public class SectionCoverageResponse
{
    public int TeachingAssignmentId { get; set; }

    public string SectionName { get; set; } = "";

    public int TeacherUserId { get; set; }

    public string TeacherName { get; set; } = "";

    public string SubmissionStatus { get; set; } = "DRAFT";

    public DateTime? SubmittedAtUtc { get; set; }
}

// * One topic across all sections
public class TopicCoverageRowResponse
{
    public int TopicId { get; set; }

    public string TopicTitle { get; set; } = "";

    public int? ParentTopicId { get; set; }

    // ? Status per teaching assignment id
    public Dictionary<int, string> StatusBySection { get; set; } = new Dictionary<int, string>();

    public bool IsCommon { get; set; }
}

// * Why drafting can or cannot start
public class DraftingReadinessResponse
{
    public bool CanStartDrafting { get; set; }

    public List<string> Reasons { get; set; } = new List<string>();

    public bool IsCurrentExam { get; set; }

    public bool SetterAssigned { get; set; }

    public bool ClosConfirmed { get; set; }

    public int SectionsSubmitted { get; set; }

    public int SectionsRequired { get; set; }

    public List<string> MissingSections { get; set; } = new List<string>();

    public int CommonTopicCount { get; set; }
}

// * Coverage of every section and the common topics derived from it
public class CoverageMatrixResponse
{
    public int CourseExamId { get; set; }

    public string CourseCode { get; set; } = "";

    public string CourseTitle { get; set; } = "";

    public string ExamType { get; set; } = "";

    public bool ScopeLocked { get; set; }

    public List<SectionCoverageResponse> Sections { get; set; } = new List<SectionCoverageResponse>();

    // ? Sections of the offering with no current teacher; they block common topics
    public List<string> SectionsWithoutTeacher { get; set; } = new List<string>();

    public List<TopicCoverageRowResponse> Topics { get; set; } = new List<TopicCoverageRowResponse>();

    // ? Locked topics once drafting has started, otherwise the topics computed from submitted coverage
    public List<OutlineTopicResponse> CommonTopics { get; set; } = new List<OutlineTopicResponse>();

    public bool CommonTopicsLocked { get; set; }

    public DraftingReadinessResponse Readiness { get; set; } = new DraftingReadinessResponse();
}

// * POST /api/teacher/papers/{paperId}/drafts
public class StartDraftingRequest
{
    [MaxLength(500)]
    public string? Reason { get; set; }
}

public class DraftStartedResponse
{
    public int PaperId { get; set; }

    public int PaperVersionId { get; set; }

    public int RevisionNumber { get; set; }

    public decimal RequiredMarks { get; set; }

    public int DurationMinutes { get; set; }

    public List<OutlineTopicResponse> CommonTopics { get; set; } = new List<OutlineTopicResponse>();
}
