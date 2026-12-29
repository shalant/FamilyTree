using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FamilyTree.Core.Migrations;

/// <inheritdoc />
public partial class AddMarriageDatePrecision : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "StartDatePrecision",
            table: "Relationships",
            type: "nvarchar(20)",
            maxLength: 20,
            nullable: false,
            defaultValue: "Unspecified");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "StartDatePrecision",
            table: "Relationships");
    }
}
