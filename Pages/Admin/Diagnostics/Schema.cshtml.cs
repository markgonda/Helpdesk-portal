using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Authorization;
using PublicTicketSystem.Data;
using Microsoft.EntityFrameworkCore;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Linq;

namespace PublicTicketSystem.Pages.Admin.Diagnostics;

[Authorize(Roles = "Admin")]
public class SchemaModel : PageModel
{
    private readonly ApplicationDbContext _db;
    public SchemaModel(ApplicationDbContext db) => _db = db;

    public record ForeignKeyInfo(string ConstraintName, string DependentSchema, string DependentTable, string PrincipalSchema, string PrincipalTable, string DbDeleteRule, string EfDeleteBehavior);

    // Intermediate type for inspecting EF Core foreign key metadata (avoid anonymous type to keep method type inference simple)
    private record EfFkInfo(string Constraint, string DepSchema, string DepTable, string PrincipalSchema, string PrincipalTable, string EfDelete);

    public List<ForeignKeyInfo> ForeignKeys { get; set; } = new();

    public async Task OnGetAsync()
    {
        // Inspect EF Core model for configured delete behaviors
        var efFks = _db.Model.GetEntityTypes()
            .SelectMany(et => et.GetForeignKeys().Select(fk => new EfFkInfo(
                fk.GetConstraintName() ?? string.Empty,
                fk.DeclaringEntityType.GetSchema() ?? string.Empty,
                fk.DeclaringEntityType.GetTableName() ?? fk.DeclaringEntityType.Name,
                fk.PrincipalEntityType.GetSchema() ?? string.Empty,
                fk.PrincipalEntityType.GetTableName() ?? fk.PrincipalEntityType.Name,
                fk.DeleteBehavior.ToString()
            )))
            .ToList();

        // Query PostgreSQL information_schema to get actual delete rules
        var sql = @"
SELECT rc.constraint_name,
       kcu.table_schema AS dependent_schema,
       kcu.table_name AS dependent_table,
       ccu.table_schema AS principal_schema,
       ccu.table_name AS principal_table,
       rc.delete_rule
FROM information_schema.referential_constraints rc
JOIN information_schema.key_column_usage kcu ON rc.constraint_name = kcu.constraint_name AND rc.constraint_schema = kcu.constraint_schema
JOIN information_schema.constraint_column_usage ccu ON rc.unique_constraint_name = ccu.constraint_name AND rc.constraint_schema = ccu.constraint_schema
GROUP BY rc.constraint_name, kcu.table_schema, kcu.table_name, ccu.table_schema, ccu.table_name, rc.delete_rule;";

        try
        {
            List<ForeignKeyInfo> rows = new();
            await using var cmd = _db.Database.GetDbConnection().CreateCommand();
            cmd.CommandText = sql;
            var conn = cmd.Connection;
            if (conn != null && conn.State != System.Data.ConnectionState.Open) await conn.OpenAsync();
            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                var name = reader.GetString(0);
                var depSchema = reader.IsDBNull(1) ? string.Empty : reader.GetString(1);
                var depTable = reader.IsDBNull(2) ? string.Empty : reader.GetString(2);
                var priSchema = reader.IsDBNull(3) ? string.Empty : reader.GetString(3);
                var priTable = reader.IsDBNull(4) ? string.Empty : reader.GetString(4);
                var deleteRule = reader.IsDBNull(5) ? string.Empty : reader.GetString(5);

                // find EF mapping for delete behavior if available
                var ef = efFks.FirstOrDefault(f => string.Equals(f.Constraint, name, System.StringComparison.OrdinalIgnoreCase));
                var efBehavior = ef?.EfDelete ?? "(not configured in model)";

                rows.Add(new(name, depSchema, depTable, priSchema, priTable, deleteRule, efBehavior));
            }

            ForeignKeys = rows.OrderBy(r => r.DependentTable).ThenBy(r => r.ConstraintName).ToList();
        }
        catch
        {
            // If querying information_schema fails (non-Postgres DB), fallback to EF-only listing
            ForeignKeys = efFks.Select<EfFkInfo, ForeignKeyInfo>(f => new ForeignKeyInfo(f.Constraint ?? string.Empty, f.DepSchema ?? string.Empty, f.DepTable, f.PrincipalSchema ?? string.Empty, f.PrincipalTable, "(db unknown)", f.EfDelete)).ToList();
        }
    }
}
