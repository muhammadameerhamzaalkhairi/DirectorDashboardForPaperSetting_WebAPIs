using System.ComponentModel.DataAnnotations;

namespace WebAPIs.Models.Similarity;

// * Comparison modes from the project documents
public static class SimilarityModes
{
    // ? Identical question content (stem, ordered parts and images), computed in SQL Server
    public const string Exact = "EXACT";

    // ? Similar in wording or meaning, scored by the local MiniLM model
    public const string Semantic = "SEMANTIC";
}

// * POST /api/paper-versions/{versionId}/similarity
public class StartSimilarityRequest
{
    [Required]
    [RegularExpression("^(EXACT|SEMANTIC)$", ErrorMessage = "mode must be EXACT or SEMANTIC.")]
    public string Mode { get; set; } = SimilarityModes.Exact;
}

// * Score against one approved past paper
public class SimilaritySourceResponse
{
    public int SourceVersionId { get; set; }

    public string SessionName { get; set; } = "";

    public string ExamType { get; set; } = "";

    public int RevisionNumber { get; set; }

    public decimal SimilarityPercent { get; set; }

    public int MatchedCurrentQuestions { get; set; }

    public int CurrentMainQuestions { get; set; }
}

// * One current question that matches one past question
public class QuestionMatchResponse
{
    public int CurrentItemId { get; set; }

    public int CurrentQuestionNumber { get; set; }

    public string CurrentQuestion { get; set; } = "";

    public int SourceItemId { get; set; }

    public int SourceVersionId { get; set; }

    public string SourceSessionName { get; set; } = "";

    public string SourceExamType { get; set; } = "";

    public int SourceQuestionNumber { get; set; }

    public string SourceQuestion { get; set; } = "";

    public decimal SimilarityPercent { get; set; }

    // ? For example "Q3 is 78% similar to Q5 from Fall 2025 Mid."
    public string Summary { get; set; } = "";
}

public class SimilarityReportResponse
{
    public int RunId { get; set; }

    public int PaperVersionId { get; set; }

    public string Mode { get; set; } = "";

    // ? "exact match" or "similar in wording or meaning"
    public string MatchKind { get; set; } = "";

    // ? PENDING, COMPLETED or FAILED
    public string Status { get; set; } = "";

    public string Algorithm { get; set; } = "";

    public string AggregationMethod { get; set; } = "";

    public decimal? OverallPercent { get; set; }

    public DateTime? ComputedAtUtc { get; set; }

    public string CourseCode { get; set; } = "";

    public string SessionName { get; set; } = "";

    public string ExamType { get; set; } = "";

    public int RevisionNumber { get; set; }

    public List<SimilaritySourceResponse> Sources { get; set; } = new List<SimilaritySourceResponse>();

    public List<QuestionMatchResponse> Matches { get; set; } = new List<QuestionMatchResponse>();
}

// * A previous check of a paper version
public class SimilarityRunSummary
{
    public int RunId { get; set; }

    public string Mode { get; set; } = "";

    public string Status { get; set; } = "";

    public decimal? OverallPercent { get; set; }

    public DateTime? ComputedAtUtc { get; set; }

    // ? True when the draft changed after the check; run it again for a current report
    public bool IsStale { get; set; }
}
