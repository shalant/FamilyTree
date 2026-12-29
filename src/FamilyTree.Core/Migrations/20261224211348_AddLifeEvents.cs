using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FamilyTree.Core.Migrations;

/// <inheritdoc />
public partial class AddLifeEvents : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "LifeEvents",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false, defaultValueSql: "newsequentialid()"),
                FamilyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Type = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                Title = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                Date = table.Column<DateOnly>(type: "date", nullable: true),
                DatePrecision = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                EndDate = table.Column<DateOnly>(type: "date", nullable: true),
                EndDatePrecision = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                Place = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                Notes = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                UpdatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                DeletedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_LifeEvents", x => x.Id);
                table.ForeignKey(
                    name: "FK_LifeEvents_Families_FamilyId",
                    column: x => x.FamilyId,
                    principalTable: "Families",
                    principalColumn: "Id");
            });

        migrationBuilder.CreateTable(
            name: "LifeEventPeople",
            columns: table => new
            {
                LifeEventId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                PersonId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_LifeEventPeople", x => new { x.LifeEventId, x.PersonId });
                table.ForeignKey(
                    name: "FK_LifeEventPeople_LifeEvents_LifeEventId",
                    column: x => x.LifeEventId,
                    principalTable: "LifeEvents",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_LifeEventPeople_People_PersonId",
                    column: x => x.PersonId,
                    principalTable: "People",
                    principalColumn: "Id");
            });

        migrationBuilder.CreateIndex(
            name: "IX_LifeEventPeople_PersonId",
            table: "LifeEventPeople",
            column: "PersonId");

        migrationBuilder.CreateIndex(
            name: "IX_LifeEvents_FamilyId",
            table: "LifeEvents",
            column: "FamilyId");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "LifeEventPeople");

        migrationBuilder.DropTable(
            name: "LifeEvents");
    }
}
