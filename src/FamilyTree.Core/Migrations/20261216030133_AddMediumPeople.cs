using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FamilyTree.Core.Migrations
{
    /// <inheritdoc />
    public partial class AddMediumPeople : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "MediaPeople",
                columns: table => new
                {
                    MediumId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PersonId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MediaPeople", x => new { x.MediumId, x.PersonId });
                    table.ForeignKey(
                        name: "FK_MediaPeople_Media_MediumId",
                        column: x => x.MediumId,
                        principalTable: "Media",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_MediaPeople_People_PersonId",
                        column: x => x.PersonId,
                        principalTable: "People",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateIndex(
                name: "IX_MediaPeople_PersonId",
                table: "MediaPeople",
                column: "PersonId");

            // Every existing photo shows its owner, so each has one tag from the start.
            // Soft-deleted photos are copied too: their tags must be there if one is restored.
            migrationBuilder.Sql(
                "INSERT INTO MediaPeople (MediumId, PersonId) SELECT Id, PersonId FROM Media");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "MediaPeople");
        }
    }
}
