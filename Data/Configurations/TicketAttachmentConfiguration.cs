using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PublicTicketSystem.Models;

namespace PublicTicketSystem.Data.Configurations
{
    public sealed class TicketAttachmentConfiguration : IEntityTypeConfiguration<TicketAttachment>
    {
        public void Configure(EntityTypeBuilder<TicketAttachment> builder)
        {
            builder.ToTable("TicketAttachments", schema: "ticket_system");

            builder.HasKey(a => a.Id);

            builder.Property(a => a.FileName)
                   .IsRequired()
                   .HasMaxLength(255);

            builder.Property(a => a.FilePath)
                   .IsRequired()
                   .HasMaxLength(1000);

            builder.Property(a => a.UploadedAt)
                   .HasDefaultValueSql("CURRENT_TIMESTAMP");

            builder.HasOne(a => a.Ticket)
                   .WithMany(t => t.Attachments)
                   .HasForeignKey(a => a.TicketId)
                   .OnDelete(DeleteBehavior.Cascade)
                   .IsRequired();

            builder.HasOne(a => a.UploadedByUser)
                   .WithMany()
                   .HasForeignKey(a => a.UploadedByUserId)
                   .OnDelete(DeleteBehavior.Restrict)
                   .IsRequired();

            builder.HasIndex(a => a.TicketId);
            builder.HasIndex(a => a.UploadedByUserId);
        }
    }
}
