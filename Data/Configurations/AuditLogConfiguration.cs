using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PublicTicketSystem.Models;

namespace PublicTicketSystem.Data.Configurations
{
    public sealed class AuditLogConfiguration : IEntityTypeConfiguration<AuditLog>
    {
        public void Configure(EntityTypeBuilder<AuditLog> builder)
        {
            builder.ToTable("AuditLogs", schema: "ticket_system");

            builder.HasKey(a => a.Id);

            builder.Property(a => a.EntityName)
                   .IsRequired()
                   .HasMaxLength(100);

            builder.Property(a => a.Action)
                   .IsRequired()
                   .HasMaxLength(100);

            builder.Property(a => a.Changes)
                   .HasMaxLength(4000);

            builder.Property(a => a.Timestamp)
                   .HasDefaultValueSql("CURRENT_TIMESTAMP");

            builder.HasOne(a => a.User)
                   .WithMany()
                   .HasForeignKey(a => a.UserId)
                   .OnDelete(DeleteBehavior.SetNull);

            builder.HasIndex(a => new { a.EntityName, a.EntityId });
            builder.HasIndex(a => a.UserId);
            builder.HasIndex(a => a.Timestamp);
        }
    }
}
