using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Holidays;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Frappe.Branches.Infrastructure.Persistence.Holidays;

internal sealed class HolidayQuestionConfiguration : IEntityTypeConfiguration<HolidayQuestion>
{
    public void Configure(EntityTypeBuilder<HolidayQuestion> builder)
    {
        builder.ToTable("holiday_questions", table =>
            table.HasCheckConstraint("ck_holiday_questions_moved", "moved_to IS NULL OR is_gone")
        );
        builder.HasKey(question => question.Id);
        builder.Ignore(question => question.Holiday);
        builder.Property(question => question.Calendar).HasMaxLength(HolidayName.MaxCalendar);
        builder.Property(question => question.Key).HasColumnName("holiday_key").HasMaxLength(HolidayName.MaxKey);
        builder
            .HasIndex(question => new
            {
                question.Day,
                question.Calendar,
                question.Key,
            })
            .IsUnique()
            .HasDatabaseName(BranchesConstraints.UniqueQuestion);
        builder.OwnsMany(question => question.Replies, KeepReplies);
        builder.Navigation(question => question.Replies).UsePropertyAccessMode(PropertyAccessMode.Field);
    }

    /// <summary>A branch that is deleted takes what it said with it.</summary>
    private static void KeepReplies(OwnedNavigationBuilder<HolidayQuestion, HolidayReply> replies)
    {
        replies.ToTable("holiday_answers", table =>
            table.HasCheckConstraint("ck_holiday_answers_said", "answer IS NOT NULL OR asked_on IS NOT NULL")
        );
        replies.WithOwner().HasForeignKey("question_id");
        replies.HasKey("question_id", nameof(HolidayReply.BranchId));
        replies.Property(reply => reply.Answer).HasMaxLength(20);
        replies.HasOne<Branch>().WithMany().HasForeignKey(reply => reply.BranchId).OnDelete(DeleteBehavior.Cascade);
    }
}
