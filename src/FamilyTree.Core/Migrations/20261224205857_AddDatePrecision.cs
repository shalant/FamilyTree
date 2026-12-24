using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FamilyTree.Core.Migrations;

/// <inheritdoc />
public partial class AddDatePrecision : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "EndDatePrecision",
            table: "Relationships",
            type: "nvarchar(20)",
            maxLength: 20,
            nullable: false,
            defaultValue: "Unspecified");

        migrationBuilder.AddColumn<string>(
            name: "BirthDatePrecision",
            table: "People",
            type: "nvarchar(20)",
            maxLength: 20,
            nullable: false,
            defaultValue: "Unspecified");

        migrationBuilder.AddColumn<string>(
            name: "DeathDatePrecision",
            table: "People",
            type: "nvarchar(20)",
            maxLength: 20,
            nullable: false,
            defaultValue: "Unspecified");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "EndDatePrecision",
            table: "Relationships");

        migrationBuilder.DropColumn(
            name: "BirthDatePrecision",
            table: "People");

        migrationBuilder.DropColumn(
            name: "DeathDatePrecision",
            table: "People");
    }
}
