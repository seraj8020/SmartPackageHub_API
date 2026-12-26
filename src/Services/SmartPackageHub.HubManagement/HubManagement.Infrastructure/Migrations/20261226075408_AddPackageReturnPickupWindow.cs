using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HubManagement.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddPackageReturnPickupWindow : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "PickupWindowEndUtc",
                table: "PackageReturns",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PickupWindowLabel",
                table: "PackageReturns",
                type: "character varying(80)",
                maxLength: 80,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "PickupWindowStartUtc",
                table: "PackageReturns",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_PackageReturns_SocietyId_Status_PickupWindowStartUtc",
                table: "PackageReturns",
                columns: new[] { "SocietyId", "Status", "PickupWindowStartUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_PackageReturns_SocietyId_Status_PickupWindowStartUtc",
                table: "PackageReturns");

            migrationBuilder.DropColumn(
                name: "PickupWindowEndUtc",
                table: "PackageReturns");

            migrationBuilder.DropColumn(
                name: "PickupWindowLabel",
                table: "PackageReturns");

            migrationBuilder.DropColumn(
                name: "PickupWindowStartUtc",
                table: "PackageReturns");
        }
    }
}
