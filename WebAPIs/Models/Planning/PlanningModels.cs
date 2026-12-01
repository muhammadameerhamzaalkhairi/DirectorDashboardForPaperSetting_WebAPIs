using System.ComponentModel.DataAnnotations;

namespace WebAPIs.Models.Planning;

// * The current setter of a paper
public class SetterResponse
{
    public int UserId { get; set; }

    public string FullName { get; set; } = "";

    public DateTime AssignedAtUtc { get; set; }

    // ? Null until the exam's datesheet is published
    public DateTime? DueAtUtc { get; set; }

    public string? DueAtLocal { get; set; }
}

// * One course exam (Mid or Final of one offering) in a planning list
public class CourseExamSummaryResponse
{
    public int CourseExamId { get; set; }

    public int OfferingId { get; set; }

    public string CourseCode { get; set; } = "";

    public string CourseTitle { get; set; } = "";

    public string SessionName { get; set; } = "";

    public int ExamCycleId { get; set; }

    public string ExamType { get; set; } = "";

    public string LeadDepartmentCode { get; set; } = "";

    public decimal RequiredMarks { get; set; }

    public int DurationMinutes { get; set; }

    // ? Planning closes when drafting locks the exam scope
    public bool ScopeLocked { get; set; }

    // ? Papers can be planned for any exam but drafted only for the current one
    public bool IsCurrentExam { get; set; }

    public int TeacherCount { get; set; }

    public int? PaperId { get; set; }

    public string? PaperStatus { get; set; }

    public SetterResponse? Setter { get; set; }

    public int ConfirmedCloCount { get; set; }

    public int ProposalCount { get; set; }
}

// * A teacher who can set this paper
public class SetterChoiceResponse
{
    public int TeacherUserId { get; set; }

    public string FullName { get; set; } = "";

    public List<string> Sections { get; set; } = new List<string>();

    // ? True for the Section A teacher when exactly one teacher teaches the A sections
    public bool IsDefault { get; set; }
}

// * One CLO of the course outline with its proposals and HOD confirmation
public class ExamCloResponse
{
    public int CloId { get; set; }

    public string CloCode { get; set; } = "";

    public string CloStatement { get; set; } = "";

    public List<string> ProposedBy { get; set; } = new List<string>();

    public bool ProposedByMe { get; set; }

    // ? Confirmed by the HOD for this exam
    public bool Confirmed { get; set; }

    // ? What the HOD screen ticks: the confirmed set, or every proposed CLO before confirmation
    public bool Preselected { get; set; }
}

// * HOD planning screen for one course exam
public class ExamPlanningResponse
{
    public CourseExamSummaryResponse Exam { get; set; } = new CourseExamSummaryResponse();

    public List<SetterChoiceResponse> SetterChoices { get; set; } = new List<SetterChoiceResponse>();

    public int? DefaultSetterUserId { get; set; }

    public List<ExamCloResponse> Clos { get; set; } = new List<ExamCloResponse>();
}

// * Teacher's CLO screen for one course exam
public class TeacherExamClosResponse
{
    public CourseExamSummaryResponse Exam { get; set; } = new CourseExamSummaryResponse();

    public int OutlineId { get; set; }

    public List<ExamCloResponse> Clos { get; set; } = new List<ExamCloResponse>();
}

// * PUT .../setter
public class AssignSetterRequest
{
    [Range(1, int.MaxValue)]
    public int TeacherUserId { get; set; }
}

// * PUT .../clo-proposal (teacher) and PUT .../clos (HOD)
public class CloSelectionRequest
{
    [Required]
    [MinLength(1, ErrorMessage = "Select at least one CLO.")]
    public List<int> CloIds { get; set; } = new List<int>();
}

// * POST .../clos and PUT /api/teacher/clos/{cloId}: a course learning outcome
public class CloRequest
{
    [Required]
    [MaxLength(40)]
    public string CloCode { get; set; } = "";

    [Required]
    [MaxLength(4000)]
    public string CloStatement { get; set; } = "";
}

// * POST /api/hod/offerings/{offeringId}/course-exams: plan an exam the workbook did not configure (usually Final)
public class ConfigureCourseExamRequest
{
    [Required]
    [RegularExpression("^(Mid|Final)$", ErrorMessage = "examType must be Mid or Final.")]
    public string ExamType { get; set; } = "";

    [Range(1, 1000)]
    public decimal RequiredMarks { get; set; }

    [Range(1, 600)]
    public int DurationMinutes { get; set; }
}

// * POST /api/datacell/exam-cycles: lets a Final be planned before its datesheet arrives
public class AddExamCycleRequest
{
    [Required]
    [MaxLength(200)]
    public string SessionName { get; set; } = "";

    [Required]
    [RegularExpression("^(Mid|Final)$", ErrorMessage = "examType must be Mid or Final.")]
    public string ExamType { get; set; } = "";
}

public class ExamCycleResponse
{
    public int ExamCycleId { get; set; }

    public string SessionName { get; set; } = "";

    public string ExamType { get; set; } = "";
}
