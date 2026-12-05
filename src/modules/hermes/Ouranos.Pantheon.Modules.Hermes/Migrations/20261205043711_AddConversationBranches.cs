using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ouranos.Pantheon.Modules.Hermes.Migrations;

/// <inheritdoc />
public partial class AddConversationBranches : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<Guid>(
            name: "parent_id",
            schema: "hermes",
            table: "messages",
            type: "uuid",
            nullable: true
        );

        migrationBuilder.AddColumn<Guid>(
            name: "active_message_id",
            schema: "hermes",
            table: "conversations",
            type: "uuid",
            nullable: true
        );

        migrationBuilder.CreateIndex(
            name: "ix_messages_parent_id",
            schema: "hermes",
            table: "messages",
            column: "parent_id"
        );

        migrationBuilder.AddForeignKey(
            name: "fk_messages_messages_parent_id",
            schema: "hermes",
            table: "messages",
            column: "parent_id",
            principalSchema: "hermes",
            principalTable: "messages",
            principalColumn: "id",
            onDelete: ReferentialAction.Cascade
        );

        // Conversations saved so far are one branch: each message follows the one before it, and
        // the last is the active one.
        migrationBuilder.Sql(
            """
            UPDATE hermes.messages AS m
            SET parent_id = p.parent_id
            FROM (
                SELECT id, LAG(id) OVER (
                    PARTITION BY conversation_id ORDER BY sort_order, created_at, id
                ) AS parent_id
                FROM hermes.messages
            ) AS p
            WHERE m.id = p.id;

            UPDATE hermes.conversations AS c
            SET active_message_id = (
                SELECT m.id
                FROM hermes.messages AS m
                WHERE m.conversation_id = c.id
                ORDER BY m.sort_order DESC, m.created_at DESC, m.id DESC
                LIMIT 1
            );
            """
        );
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "fk_messages_messages_parent_id",
            schema: "hermes",
            table: "messages"
        );

        migrationBuilder.DropIndex(
            name: "ix_messages_parent_id",
            schema: "hermes",
            table: "messages"
        );

        migrationBuilder.DropColumn(name: "parent_id", schema: "hermes", table: "messages");

        migrationBuilder.DropColumn(
            name: "active_message_id",
            schema: "hermes",
            table: "conversations"
        );
    }
}
