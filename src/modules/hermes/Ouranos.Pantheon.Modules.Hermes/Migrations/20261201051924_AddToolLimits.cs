using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ouranos.Pantheon.Modules.Hermes.Migrations;

/// <inheritdoc />
public partial class AddToolLimits : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "limits_max_tool_calls_per_round",
            schema: "hermes",
            table: "tool_sets",
            type: "integer",
            nullable: true
        );

        migrationBuilder.AddColumn<int>(
            name: "limits_max_tool_output_characters",
            schema: "hermes",
            table: "tool_sets",
            type: "integer",
            nullable: true
        );

        migrationBuilder.AddColumn<int>(
            name: "limits_max_tool_rounds",
            schema: "hermes",
            table: "tool_sets",
            type: "integer",
            nullable: true
        );

        migrationBuilder.AddColumn<int>(
            name: "rounds",
            schema: "hermes",
            table: "message_parts",
            type: "integer",
            nullable: true
        );
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "limits_max_tool_calls_per_round",
            schema: "hermes",
            table: "tool_sets"
        );

        migrationBuilder.DropColumn(
            name: "limits_max_tool_output_characters",
            schema: "hermes",
            table: "tool_sets"
        );

        migrationBuilder.DropColumn(
            name: "limits_max_tool_rounds",
            schema: "hermes",
            table: "tool_sets"
        );

        migrationBuilder.DropColumn(name: "rounds", schema: "hermes", table: "message_parts");
    }
}
