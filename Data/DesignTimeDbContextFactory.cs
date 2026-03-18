using System;
using System.IO;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.Configuration;

namespace PublicTicketSystem.Data
{
    public class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<ApplicationDbContext>
    {
        public ApplicationDbContext CreateDbContext(string[] args)
        {
            var env = Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT") ?? "Development";

            var config = new ConfigurationBuilder()
                .SetBasePath(Directory.GetCurrentDirectory())
                .AddJsonFile("appsettings.json", optional: false, reloadOnChange: false)
                .AddJsonFile($"appsettings.{env}.json", optional: true, reloadOnChange: false)
                .AddEnvironmentVariables()
                .Build();

            var provider = (config["DatabaseProvider"] ?? "Sqlite").Trim();
            var sqliteConnection = config.GetConnectionString("SqliteConnection") ?? "Data Source=App_Data/helpdesk-portal.db";
            var postgresConnection = config.GetConnectionString("DefaultConnection") ?? "Host=localhost;Port=5432;Database=helpdesk;Username=postgres;Password=CHANGE_ME;Search Path=ticket_system;";

            var optionsBuilder = new DbContextOptionsBuilder<ApplicationDbContext>();
            if (string.Equals(provider, "Postgres", StringComparison.OrdinalIgnoreCase) || string.Equals(provider, "PostgreSQL", StringComparison.OrdinalIgnoreCase))
            {
                optionsBuilder.UseNpgsql(postgresConnection, npgsql => npgsql.MigrationsHistoryTable("__EFMigrationsHistory", "ticket_system"));
            }
            else
            {
                optionsBuilder.UseSqlite(sqliteConnection);
            }

            return new ApplicationDbContext(optionsBuilder.Options);
        }
    }
}
