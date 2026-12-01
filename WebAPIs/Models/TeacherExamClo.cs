using System;
using System.Collections.Generic;

namespace WebAPIs.Models;

public partial class TeacherExamClo
{
    public int CourseExamId { get; set; }

    public int TeacherUserId { get; set; }

    public int CloId { get; set; }

    public DateTime SelectedAt { get; set; }

    public virtual Clo Clo { get; set; } = null!;

    public virtual CourseExam CourseExam { get; set; } = null!;

    public virtual AppUser TeacherUser { get; set; } = null!;
}
