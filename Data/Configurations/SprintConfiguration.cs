using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PublicTicketSystem.Models;

namespace PublicTicketSystem.Data.Configurations
{
    public sealed class SprintConfiguration : IEntityTypeConfiguration<Sprint>
    {
        public void Configure(EntityTypeBuilder<Sprint> builder)
        {
            builder.ToTable("Sprints", schema: "ticket_system");

            builder.HasKey(s => s.Id);

            builder.Property(s => s.Name)
                   .IsRequired()
                   .HasMaxLength(200);

            builder.Property(s => s.StartDate)
                   .IsRequired();

            builder.Property(s => s.EndDate)
                   .IsRequired();

            builder.HasOne(s => s.Project)
                   .WithMany(p => p.Sprints)
                   .HasForeignKey(s => s.ProjectId)
                   .OnDelete(DeleteBehavior.Cascade)
                   .IsRequired();

            builder.HasIndex(s => new { s.ProjectId, s.StartDate, s.EndDate });
        }
    }
}
