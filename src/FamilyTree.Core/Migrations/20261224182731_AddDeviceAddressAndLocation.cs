using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FamilyTree.Core.Migrations;

/// <inheritdoc />
public partial class AddDeviceAddressAndLocation : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "IpAddress",
            table: "UserDevices",
            type: "nvarchar(45)",
            maxLength: 45,
            nullable: true);

        migrationBuilder.AddColumn<DateTime>(
            name: "IpSeenAt",
            table: "UserDevices",
            type: "datetime2",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "Location",
            table: "UserDevices",
            type: "nvarchar(200)",
            maxLength: 200,
            nullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "IpAddress",
            table: "UserDevices");

        migrationBuilder.DropColumn(
            name: "IpSeenAt",
            table: "UserDevices");

        migrationBuilder.DropColumn(
            name: "Location",
            table: "UserDevices");
    }
}
