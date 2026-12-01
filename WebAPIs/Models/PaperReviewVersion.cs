using System;
using System.Collections.Generic;

namespace WebAPIs.Models;

public partial class PaperReviewVersion
{
    public int SubmissionId { get; set; }

    public int PaperVersionId { get; set; }

    public virtual PaperVersion PaperVersion { get; set; } = null!;

    public virtual ICollection<Review> Reviews { get; set; } = new List<Review>();

    public virtual PaperSubmission Submission { get; set; } = null!;
}
