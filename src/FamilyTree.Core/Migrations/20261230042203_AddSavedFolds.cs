using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FamilyTree.Core.Migrations;

/// <inheritdoc />
public partial class _20261230042203_AddSavedFolds : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "SavedFolds",
            columns: table => new
            {
                PersonId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Layout = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                TreeKey = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                Heads = table.Column<string>(type: "nvarchar(max)", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_SavedFolds", x => new { x.PersonId, x.Layout });
            });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "SavedFolds");
    }
}
