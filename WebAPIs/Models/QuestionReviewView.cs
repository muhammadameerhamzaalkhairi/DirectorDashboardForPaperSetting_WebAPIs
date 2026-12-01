using System;
using System.Collections.Generic;

namespace WebAPIs.Models;

public partial class QuestionReviewView
{
    public int PaperItemId { get; set; }

    public int ReviewerUserId { get; set; }

    public DateTime FirstViewedAt { get; set; }

    public virtual PaperItem PaperItem { get; set; } = null!;

    public virtual AppUser ReviewerUser { get; set; } = null!;
}
