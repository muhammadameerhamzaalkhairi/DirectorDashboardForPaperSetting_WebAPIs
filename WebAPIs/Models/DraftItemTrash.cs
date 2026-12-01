using System;
using System.Collections.Generic;

namespace WebAPIs.Models;

public partial class DraftItemTrash
{
    public int PaperItemId { get; set; }

    public string OriginalPlacement { get; set; } = null!;

    public int RemovedByUserId { get; set; }

    public DateTime RemovedAt { get; set; }

    public virtual PaperItem PaperItem { get; set; } = null!;

    public virtual AppUser RemovedByUser { get; set; } = null!;
}
