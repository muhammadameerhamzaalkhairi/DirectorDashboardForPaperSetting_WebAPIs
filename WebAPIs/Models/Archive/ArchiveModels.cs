using System.ComponentModel.DataAnnotations;
using WebAPIs.Models.Workspace;

namespace WebAPIs.Models.Archive;

// * An approved past paper of the same course that may be reused
public class ArchiveSourceResponse
{
    public int SourceVersionId { get; set; }

    public string CourseCode { get; set; } = "";

    public string SessionName { get; set; } = "";

    public string ExamType { get; set; } = "";

    public int RevisionNumber { get; set; }

    public int QuestionCount { get; set; }

    public decimal Marks { get; set; }
}

// * One part in the editable Paste preview, with the source values and the suggested ones for this exam
public class PastePreviewPart
{
    public int Key { get; set; }

    public int? ParentKey { get; set; }

    public string Kind { get; set; } = "";

    public string Label { get; set; } = "";

    public string Text { get; set; } = "";

    public decimal? Marks { get; set; }

    public string? Difficulty { get; set; }

    public string? SourceTopicTitle { get; set; }

    // ? The matching common topic of the current exam (same topic, or same title); null = outside scope
    public int? TopicId { get; set; }
}

public class PastePreviewMapping
{
    public int? PartKey { get; set; }

    public string SourceCloCode { get; set; } = "";

    // ? The matching confirmed CLO of the current exam (same CLO, or same code); null = outside scope
    public int? ExamCloId { get; set; }
}

public class PastePreviewQuestion
{
    public int SourceItemId { get; set; }

    public int SourceQuestionNumber { get; set; }

    public string Prompt { get; set; } = "";

    public string Difficulty { get; set; } = "";

    public decimal Marks { get; set; }

    public int ImageCount { get; set; }

    public List<PastePreviewPart> Parts { get; set; } = new List<PastePreviewPart>();

    public List<PastePreviewMapping> CloMappings { get; set; } = new List<PastePreviewMapping>();

    // ? Topics or CLOs outside the current exam's scope, to fix or remove before confirming
    public List<string> Issues { get; set; } = new List<string>();
}

// * Effect of pasting on the current draft
public class PasteImpactResponse
{
    public int QuestionCount { get; set; }

    public decimal PastedMarks { get; set; }

    public decimal CurrentMainMarks { get; set; }

    public decimal MainMarksAfterPaste { get; set; }

    public decimal RequiredMarks { get; set; }

    public int QuestionsWithIssues { get; set; }
}

public class PastePreviewResponse
{
    public ArchiveSourceResponse Source { get; set; } = new ArchiveSourceResponse();

    public string? SourceInstructions { get; set; }

    public PasteImpactResponse Impact { get; set; } = new PasteImpactResponse();

    public List<PastePreviewQuestion> Questions { get; set; } = new List<PastePreviewQuestion>();
}

// * One question as edited in the preview
public class PasteQuestionRequest
{
    [Range(1, int.MaxValue)]
    public int SourceItemId { get; set; }

    [Required]
    [MaxLength(20000)]
    public string Prompt { get; set; } = "";

    [Required]
    [RegularExpression("^(EASY|MEDIUM|HARD)$", ErrorMessage = "difficulty must be EASY, MEDIUM or HARD.")]
    public string Difficulty { get; set; } = "";

    [Required]
    public List<QuestionPartRequest> Parts { get; set; } = new List<QuestionPartRequest>();

    [Required]
    public List<CloMappingRequest> CloMappings { get; set; } = new List<CloMappingRequest>();
}

// * POST .../paste/check: the edited selection, checked without saving
public class PasteCheckRequest
{
    [Required]
    [MinLength(1, ErrorMessage = "Select at least one question.")]
    public List<PasteQuestionRequest> Questions { get; set; } = new List<PasteQuestionRequest>();
}

// * POST .../paste: confirm the edited selection into the draft as MAIN questions
public class PasteRequest : PasteCheckRequest
{
    [Required]
    public string ExpectedRowVersion { get; set; } = "";

    public bool IncludeInstructions { get; set; }
}

public class PasteCheckResponse
{
    public bool CanPaste { get; set; }

    public PasteImpactResponse Impact { get; set; } = new PasteImpactResponse();

    // ? Problems keyed by "Source question N"
    public Dictionary<string, string[]> Problems { get; set; } = new Dictionary<string, string[]>();
}
