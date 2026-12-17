using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FamilyTree.Core.Migrations
{
    /// <summary>
    /// Replaces AppUser.IsAdmin with AppUser.Role (Member 0, Editor 1, Admin 2), so an Editor
    /// can sit between the two (2026-12-16). Admins are copied across before IsAdmin goes;
    /// EF's generated order dropped it first, which would have made every Admin a Member.
    /// </summary>
    public partial class ReplaceIsAdminWithRole : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "Role",
                table: "AspNetUsers",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.Sql("UPDATE AspNetUsers SET Role = 2 WHERE IsAdmin = 1");

            migrationBuilder.DropColumn(
                name: "IsAdmin",
                table: "AspNetUsers");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsAdmin",
                table: "AspNetUsers",
                type: "bit",
                nullable: false,
                defaultValue: false);

            // An Editor has no equivalent before this migration and goes back to Member.
            migrationBuilder.Sql("UPDATE AspNetUsers SET IsAdmin = 1 WHERE Role = 2");

            migrationBuilder.DropColumn(
                name: "Role",
                table: "AspNetUsers");
        }
    }
}
