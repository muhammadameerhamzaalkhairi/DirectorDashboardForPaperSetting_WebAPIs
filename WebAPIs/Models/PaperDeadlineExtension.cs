using System;
using System.Collections.Generic;

namespace WebAPIs.Models;

public partial class PaperDeadlineExtension
{
    public int ExtensionId { get; set; }

    public int AssignmentId { get; set; }

    public DateTime PreviousDueAt { get; set; }

    public DateTime NewDueAt { get; set; }

    public string Reason { get; set; } = null!;

    public int ChangedByUserId { get; set; }

    public int? DelegationId { get; set; }

    public DateTime ChangedAt { get; set; }

    public virtual PaperAssignment Assignment { get; set; } = null!;

    public virtual AppUser ChangedByUser { get; set; } = null!;

    public virtual DirectorDelegation? Delegation { get; set; }
}
