using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TimeTracker.Infrastructure.Migrations;

public partial class DiscoveredApplications : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "DiscoveredApplications",
            columns: table => new
            {
                ProcessName = table.Column<string>(type: "TEXT", nullable: false),
                FirstSeenAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                Decision = table.Column<int>(type: "INTEGER", nullable: false)
            },
            constraints: table => table.PrimaryKey("PK_DiscoveredApplications", x => x.ProcessName));

        // Use the tracker normalization for legacy history and rules, including hidden groups.
        migrationBuilder.Sql("""
            INSERT INTO DiscoveredApplications (ProcessName, FirstSeenAt, Decision)
            SELECT name, '0001-01-01 00:00:00', 0
            FROM (
                SELECT timetracker_legacy_application_name(ProcessName) AS name FROM Sessions
                UNION
                SELECT timetracker_legacy_application_name(ProcessName) AS name FROM GroupTasks
            )
            WHERE name IS NOT NULL;
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // The old schema cannot keep pending decisions or hide their sessions.
        migrationBuilder.Sql("""
            CREATE TEMP TABLE TimeTrackerDowngradeGuard (
                Pending INTEGER CONSTRAINT "Resolve pending applications before downgrading TimeTracker" CHECK (Pending = 0)
            );
            INSERT INTO TimeTrackerDowngradeGuard (Pending)
            SELECT 1 WHERE EXISTS (SELECT 1 FROM DiscoveredApplications WHERE Decision = 1);
            DROP TABLE TimeTrackerDowngradeGuard;
            """);
        migrationBuilder.DropTable(name: "DiscoveredApplications");
    }
}
