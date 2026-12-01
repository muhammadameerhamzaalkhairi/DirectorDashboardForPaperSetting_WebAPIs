using System;
using System.Collections.Generic;

namespace WebAPIs.Models;

public partial class DeadlineReminder
{
    public int AssignmentId { get; set; }

    public DateTime DueAt { get; set; }

    public DateTime SentAt { get; set; }

    public virtual PaperAssignment Assignment { get; set; } = null!;
}
