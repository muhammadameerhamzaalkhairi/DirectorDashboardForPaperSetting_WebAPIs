using System;
using System.Collections.Generic;

namespace WebAPIs.Models;

public partial class VwApprovedArchive
{
    public int PaperVersionId { get; set; }

    public int RevisionNumber { get; set; }

    public int CourseId { get; set; }

    public string CourseCode { get; set; } = null!;

    public int SessionId { get; set; }

    public string SessionName { get; set; } = null!;

    public string ExamType { get; set; } = null!;

    public DateOnly StartsOn { get; set; }
}
