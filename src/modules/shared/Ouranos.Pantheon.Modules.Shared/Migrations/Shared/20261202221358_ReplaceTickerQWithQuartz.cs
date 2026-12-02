using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ouranos.Pantheon.Modules.Shared.Migrations.Shared;

/// <summary>
/// Hands scheduling from TickerQ to Quartz: creates the schema Quartz provisions its tables in
/// at startup and drops TickerQ's schema with its job history.
/// </summary>
public partial class ReplaceTickerQWithQuartz : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.EnsureSchema(name: "scheduler");
        migrationBuilder.Sql("DROP SCHEMA IF EXISTS ticker CASCADE;");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("DROP SCHEMA IF EXISTS scheduler CASCADE;");
    }
}
