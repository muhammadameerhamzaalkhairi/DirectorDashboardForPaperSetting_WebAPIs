using System;
using System.Collections.Generic;

namespace WebAPIs.Models;

public partial class VwExamDeadline
{
    public int ExamCycleId { get; set; }

    public int DatesheetId { get; set; }

    public DateTime? DueAt { get; set; }
}
