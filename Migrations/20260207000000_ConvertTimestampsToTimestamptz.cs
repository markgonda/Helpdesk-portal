using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PublicTicketSystem.Migrations
{
    public partial class ConvertTimestampsToTimestamptz : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Attempt to convert known timestamp columns to timestamptz in either 'ticket_system' or 'admin' schema
            // We'll run targeted ALTERs guarded by information_schema checks for each column/schema.
            // Ensure a migration logging table exists so we can record what was changed.
            migrationBuilder.CreateTable(
                name: "migration_logs",
                schema: "admin",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", Npgsql.EntityFrameworkCore.PostgreSQL.Metadata.NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    MigrationName = table.Column<string>(type: "text", nullable: false),
                    TableSchema = table.Column<string>(type: "text", nullable: true),
                    TableName = table.Column<string>(type: "text", nullable: true),
                    ColumnName = table.Column<string>(type: "text", nullable: true),
                    Changed = table.Column<bool>(type: "boolean", nullable: false),
                    RowsBefore = table.Column<long>(type: "bigint", nullable: false),
                    ExecutedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_migration_logs", x => x.Id);
                });

            void Run(string schema, string table, string column)
            {
                // DO block: if column exists and is not timestamptz, count non-null rows, alter type, then log to MigrationLogs.
                var block = $@"DO $$
DECLARE
  cnt bigint := 0;
  col_exists boolean := false;
  col_type text := NULL;
BEGIN
  SELECT EXISTS(SELECT 1 FROM information_schema.columns WHERE table_schema = '{schema}' AND table_name = '{table.ToLower()}' AND column_name = '{column.ToLower()}') INTO col_exists;
  IF col_exists THEN
    SELECT data_type FROM information_schema.columns WHERE table_schema = '{schema}' AND table_name = '{table.ToLower()}' AND column_name = '{column.ToLower()}' INTO col_type;
    IF col_type IS DISTINCT FROM 'timestamp with time zone' THEN
      EXECUTE format('SELECT count(*) FROM %I.%I WHERE %I IS NOT NULL', '{schema}', '{table}', '{column}') INTO cnt;
      EXECUTE format('ALTER TABLE %I.%I ALTER COLUMN %I TYPE timestamp with time zone USING (%I AT TIME ZONE ''UTC'')', '{schema}', '{table}', '{column}', '{column}');
      INSERT INTO admin.migration_logs(""MigrationName"",""TableSchema"",""TableName"",""ColumnName"",""Changed"",""RowsBefore"") VALUES('ConvertTimestampsToTimestamptz','{schema}','{table}','{column}', true, cnt);
    ELSE
      INSERT INTO admin.migration_logs(""MigrationName"",""TableSchema"",""TableName"",""ColumnName"",""Changed"",""RowsBefore"") VALUES('ConvertTimestampsToTimestamptz','{schema}','{table}','{column}', false, 0);
    END IF;
  END IF;
END
$$;";
                migrationBuilder.Sql(block);
            }

            var pairs = new[]
            {
                ("ticket_system","Tickets","CreatedAt"),
                ("ticket_system","TicketStars","StarredAt"),
                ("ticket_system","TicketViews","ViewedAt"),
                ("ticket_system","TicketAttachments","UploadedAt"),
                ("ticket_system","Sprints","StartDate"),
                ("ticket_system","Sprints","EndDate"),
                ("ticket_system","KnowledgeArticles","CreatedAt"),
                ("ticket_system","tbl_help_desk","CreatedAt"),
                ("ticket_system","Projects","CreatedAt"),
                ("admin","Tickets","CreatedAt"),
                ("admin","TicketStars","StarredAt"),
                ("admin","TicketViews","ViewedAt"),
                ("admin","TicketAttachments","UploadedAt"),
                ("admin","Sprints","StartDate"),
                ("admin","Sprints","EndDate"),
                ("admin","KnowledgeArticles","CreatedAt"),
                ("admin","tbl_help_desk","CreatedAt"),
                ("admin","Projects","CreatedAt")
            };

            foreach (var (schema, table, column) in pairs)
            {
                Run(schema, table, column);
            }
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // cannot reliably revert timestamptz conversion back to previous semantics
        }
    }
}
