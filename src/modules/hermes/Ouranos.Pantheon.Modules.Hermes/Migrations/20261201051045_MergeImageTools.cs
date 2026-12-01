using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ouranos.Pantheon.Modules.Hermes.Migrations;

/// <inheritdoc />
public partial class MergeImageTools : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // generate_image now also edits, so a set that only had edit_image keeps its entry under
        // the new name and every other edit_image entry goes.
        migrationBuilder.Sql(
            """
            UPDATE hermes.tool_set_tools AS edit
            SET name = 'generate_image'
            WHERE edit.source = 'Native'
              AND edit.name = 'edit_image'
              AND NOT EXISTS (
                  SELECT 1
                  FROM hermes.tool_set_tools AS generate
                  WHERE generate.tool_set_id = edit.tool_set_id
                    AND generate.source = 'Native'
                    AND generate.name = 'generate_image'
              );

            DELETE FROM hermes.tool_set_tools
            WHERE source = 'Native' AND name = 'edit_image';
            """
        );
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder) { }
}
