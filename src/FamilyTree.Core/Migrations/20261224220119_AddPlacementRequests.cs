using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FamilyTree.Core.Migrations;

/// <inheritdoc />
public partial class AddPlacementRequests : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "PlacementRequests",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false, defaultValueSql: "newsequentialid()"),
                UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                FamilyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                SubjectName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                AnchorPersonId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Words = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                ResolvedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PlacementRequests", x => x.Id);
                table.ForeignKey(
                    name: "FK_PlacementRequests_AspNetUsers_UserId",
                    column: x => x.UserId,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_PlacementRequests_Families_FamilyId",
                    column: x => x.FamilyId,
                    principalTable: "Families",
                    principalColumn: "Id");
                table.ForeignKey(
                    name: "FK_PlacementRequests_People_AnchorPersonId",
                    column: x => x.AnchorPersonId,
                    principalTable: "People",
                    principalColumn: "Id");
            });

        migrationBuilder.CreateIndex(
            name: "IX_PlacementRequests_AnchorPersonId",
            table: "PlacementRequests",
            column: "AnchorPersonId");

        migrationBuilder.CreateIndex(
            name: "IX_PlacementRequests_FamilyId",
            table: "PlacementRequests",
            column: "FamilyId");

        migrationBuilder.CreateIndex(
            name: "IX_PlacementRequests_UserId",
            table: "PlacementRequests",
            column: "UserId");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "PlacementRequests");
    }
}
