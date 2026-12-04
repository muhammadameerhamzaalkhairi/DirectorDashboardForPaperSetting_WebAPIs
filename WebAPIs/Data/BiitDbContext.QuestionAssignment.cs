using Microsoft.EntityFrameworkCore;
using WebAPIs.Models;

namespace WebAPIs.Data;

// * Kept outside the scaffolded file, so scaffolding again does not drop it
public partial class BiitDbContext
{
    public virtual DbSet<QuestionAssignment> QuestionAssignments { get; set; }

    partial void OnModelCreatingPartial(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<QuestionAssignment>(entity =>
        {
            entity.HasKey(e => e.QuestionAssignmentId);
            entity.ToTable("QUESTION_ASSIGNMENT");
            entity.Property(e => e.QuestionAssignmentId).HasColumnName("question_assignment_id");
            entity.Property(e => e.PaperId).HasColumnName("paper_id");
            entity.Property(e => e.AssignedToUserId).HasColumnName("assigned_to_user_id");
            entity.Property(e => e.AssignedByUserId).HasColumnName("assigned_by_user_id");
            entity.Property(e => e.SortOrder).HasColumnName("sort_order");
            entity.Property(e => e.QuestionId).HasColumnName("question_id");
            entity.Property(e => e.AssignedAt).HasPrecision(0).HasColumnName("assigned_at");
            entity.Property(e => e.CancelledAt).HasPrecision(0).HasColumnName("cancelled_at");
            entity.HasOne(e => e.AssignedToUser).WithMany().HasForeignKey(e => e.AssignedToUserId).OnDelete(DeleteBehavior.ClientSetNull);
        });
    }
}
