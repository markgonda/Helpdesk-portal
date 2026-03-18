using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using PublicTicketSystem.Models;

namespace PublicTicketSystem.Data.Configurations
{
    public sealed class TicketConfiguration : IEntityTypeConfiguration<Ticket>
    {
        public void Configure(EntityTypeBuilder<Ticket> builder)
        {
            builder.ToTable("Tickets", schema: "ticket_system");
            builder.HasKey(t => t.Id);

            builder.Property(t => t.Title).IsRequired().HasMaxLength(200);
            builder.Property(t => t.Description).HasMaxLength(4000);

            builder.Property(t => t.SupportGroup)
                .HasMaxLength(128)
                .HasDefaultValue("Help Desk");

            builder.Property(t => t.LastModifiedAt)
                .HasDefaultValueSql("CURRENT_TIMESTAMP");

            builder.Property(t => t.Classification)
                .HasConversion<string>()
                .HasMaxLength(64)
                .HasDefaultValue(TicketClassification.General);

            var statusConverter = new ValueConverter<TicketStatus, string>(
                v => v.ToString(),
                s => s == "Done" || s == "Resolved" ? TicketStatus.Resolved
                    : s == "InProgress" || s == "Review" ? TicketStatus.InProgress
                    : s == "Backlog" || s == "ToDo" || s == "Active" ? TicketStatus.Active
                    : TicketStatus.Active
            );

            builder.Property(t => t.Status)
                   .HasConversion(statusConverter)
                   .HasMaxLength(32);

            builder.Property(t => t.Priority)
                   .HasConversion<string>()
                   .HasMaxLength(32);

            builder.Property(t => t.CreatedAt).HasDefaultValueSql("CURRENT_TIMESTAMP");

            builder.HasOne(t => t.Project)
                   .WithMany(p => p.Tickets)
                   .HasForeignKey(t => t.ProjectId)
                   .OnDelete(DeleteBehavior.SetNull)
                   .IsRequired(false);

            builder.HasOne(t => t.Sprint)
                   .WithMany(s => s.Tickets)
                   .HasForeignKey(t => t.SprintId)
                   .OnDelete(DeleteBehavior.Restrict);

            builder.HasOne(t => t.CreatedByUser)
                   .WithMany()
                   .HasForeignKey(t => t.CreatedByUserId)
                   .OnDelete(DeleteBehavior.Restrict)
                   .IsRequired();

            builder.HasOne(t => t.AssignedToUser)
                   .WithMany()
                   .HasForeignKey(t => t.AssignedToUserId)
                   .OnDelete(DeleteBehavior.SetNull);

            builder.HasIndex(t => new { t.Status, t.Priority });
            builder.HasIndex(t => t.AssignedToUserId);
            builder.HasIndex(t => t.ProjectId);
            builder.HasIndex(t => t.SprintId);
        }
    }
}
