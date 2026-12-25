using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FamilyTree.Core.Migrations;

/// <inheritdoc />
public partial class AddStoryInvitePeople : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "StoryInvitePeople",
            columns: table => new
            {
                StoryInviteId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                PersonId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_StoryInvitePeople", x => new { x.StoryInviteId, x.PersonId });
                table.ForeignKey(
                    name: "FK_StoryInvitePeople_People_PersonId",
                    column: x => x.PersonId,
                    principalTable: "People",
                    principalColumn: "Id");
                table.ForeignKey(
                    name: "FK_StoryInvitePeople_StoryInvites_StoryInviteId",
                    column: x => x.StoryInviteId,
                    principalTable: "StoryInvites",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_StoryInvitePeople_PersonId",
            table: "StoryInvitePeople",
            column: "PersonId");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "StoryInvitePeople");
    }
}
