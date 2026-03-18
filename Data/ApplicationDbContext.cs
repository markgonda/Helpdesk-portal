using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using PublicTicketSystem.Models;
using PublicTicketSystem.Data.Configurations;

namespace PublicTicketSystem.Data
{
    public class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : IdentityDbContext<ApplicationUser>(options)
    {

        public DbSet<Project> Projects { get; set; } = default!;
        public DbSet<Sprint> Sprints { get; set; } = default!;
        public DbSet<Ticket> Tickets { get; set; } = default!;
        public DbSet<TicketComment> TicketComments { get; set; } = default!;
        public DbSet<TicketAttachment> TicketAttachments { get; set; } = default!;
        public DbSet<AuditLog> AuditLogs { get; set; } = default!;
        public DbSet<KnowledgeArticle> KnowledgeArticles { get; set; } = default!;
        public DbSet<PublicTicketSystem.Models.TicketView> TicketViews { get; set; } = default!;
        public DbSet<PublicTicketSystem.Models.TicketStar> TicketStars { get; set; } = default!;
        public DbSet<HelpDesk> HelpDesks { get; set; } = default!;
        public DbSet<OrganizationSettings> OrganizationSettings { get; set; } = default!;

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            var isSqlite = Database.ProviderName?.Contains("Sqlite", StringComparison.OrdinalIgnoreCase) == true;
            if (!isSqlite)
            {
                // Use the 'ticket_system' schema as the default so EF creates migration history and Identity
                // tables in the same schema that other admin objects live in.
                modelBuilder.HasDefaultSchema("ticket_system");
            }

            base.OnModelCreating(modelBuilder);
            // Ensure unique index for normalized username and email so usernames/emails are enforced unique at DB level
            modelBuilder.Entity<ApplicationUser>(b =>
            {
                b.HasIndex(u => u.NormalizedUserName).IsUnique();
                b.HasIndex(u => u.NormalizedEmail).IsUnique();
            });

            // Ensure KnowledgeArticle maps to the correct table/schema. Keep detailed
            // property configuration so EF enforces constraints and maps the
            // CreatedAt column to a timestamptz type in PostgreSQL.
            modelBuilder.Entity<KnowledgeArticle>(b =>
            {
                b.HasKey(a => a.Id);
                b.Property(a => a.Title).HasMaxLength(200).IsRequired();
                b.Property(a => a.Description).IsRequired();
                b.Property(a => a.Category).HasMaxLength(200);
                // Map CreatedAt to a PostgreSQL timestamptz column so time zone information
                // is preserved when reading/writing to the database.
                var createdAt = b.Property(a => a.CreatedAt)
                    .IsRequired()
                    .HasColumnName("CreatedAt");
                if (!isSqlite)
                {
                    createdAt.HasColumnType("timestamp with time zone");
                }
                b.ToTable("KnowledgeArticles", isSqlite ? null : "ticket_system");
            });

            // Ensure IsStarred is mapped
            modelBuilder.Entity<Ticket>(b =>
            {
                b.Property(t => t.IsStarred).HasDefaultValue(false);
            });

            modelBuilder.Entity<TicketView>(b =>
            {
                b.HasKey(v => v.Id);
                b.Property(v => v.ViewedAt).IsRequired();
                b.ToTable("TicketViews", isSqlite ? null : "ticket_system");
            });

            modelBuilder.Entity<TicketStar>(b =>
            {
                b.HasKey(s => s.Id);
                b.Property(s => s.StarredAt).IsRequired();
                b.ToTable("TicketStars", isSqlite ? null : "ticket_system");
            });

            // Map HelpDesk to ticket_system.tbl_help_desk
            modelBuilder.Entity<HelpDesk>(entity =>
            {
                entity.ToTable("tbl_help_desk", isSqlite ? null : "ticket_system");
            });

            modelBuilder.Entity<OrganizationSettings>(entity =>
            {
                entity.ToTable("OrganizationSettings", isSqlite ? null : "ticket_system");
                entity.HasKey(x => x.Id);
                entity.HasIndex(x => x.TenantKey).IsUnique();
                entity.Property(x => x.TenantKey).HasMaxLength(80).IsRequired();
                entity.Property(x => x.Hostnames).HasMaxLength(400);
                entity.Property(x => x.IsDefault).HasDefaultValue(false);
                entity.Property(x => x.OrganizationName).HasMaxLength(160).IsRequired();
                entity.Property(x => x.HeaderTitle).HasMaxLength(160);
                entity.Property(x => x.LoginTitle).HasMaxLength(160);
                entity.Property(x => x.LoginSubtitle).HasMaxLength(400);
                entity.Property(x => x.LogoPath).HasMaxLength(512);
                entity.Property(x => x.SupportEmail).HasMaxLength(256);
                entity.Property(x => x.ThemeColor).HasMaxLength(32);
                var updatedAt = entity.Property(x => x.UpdatedAt);
                if (!isSqlite)
                {
                    updatedAt.HasColumnType("timestamp with time zone");
                }
            });

            if (!isSqlite)
            {
                modelBuilder.ApplyConfiguration(new ProjectConfiguration());
                modelBuilder.ApplyConfiguration(new SprintConfiguration());
                modelBuilder.ApplyConfiguration(new TicketConfiguration());
                modelBuilder.ApplyConfiguration(new TicketCommentConfiguration());
                modelBuilder.ApplyConfiguration(new TicketAttachmentConfiguration());
                modelBuilder.ApplyConfiguration(new AuditLogConfiguration());
            }
            else
            {
                modelBuilder.Entity<Project>().ToTable("Projects");
                modelBuilder.Entity<Sprint>().ToTable("Sprints");
                modelBuilder.Entity<Ticket>().ToTable("Tickets");
                modelBuilder.Entity<TicketComment>().ToTable("TicketComments");
                modelBuilder.Entity<TicketAttachment>().ToTable("TicketAttachments");
                modelBuilder.Entity<AuditLog>().ToTable("AuditLogs");
            }
        }
    }
}
