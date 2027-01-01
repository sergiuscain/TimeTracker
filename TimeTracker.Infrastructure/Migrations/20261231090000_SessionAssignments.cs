using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TimeTracker.Infrastructure.Migrations;

public partial class SessionAssignments : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<Guid>(
            name: "AssignedGroupId", table: "Sessions", type: "TEXT", nullable: true);
        migrationBuilder.AddColumn<string>(
            name: "BrowserFallbackProcessName", table: "Sessions", type: "TEXT", maxLength: 256, nullable: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(name: "AssignedGroupId", table: "Sessions");
        migrationBuilder.DropColumn(name: "BrowserFallbackProcessName", table: "Sessions");
    }
}
