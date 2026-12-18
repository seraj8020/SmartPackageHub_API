using System;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using SmartPackageHub.HubManagement.Infrastructure;

#nullable disable

namespace HubManagement.Infrastructure.Migrations
{
    /// <inheritdoc />
    [DbContext(typeof(HubDbContext))]
    [Migration("20261218120000_AddDeliveredPackageRetention")]
    public partial class AddDeliveredPackageRetention : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "DeliveredPackageRetentionMonths",
                table: "Societies",
                type: "integer",
                nullable: false,
                defaultValue: 24);

            migrationBuilder.AddColumn<string>(
                name: "DeliveredPackagePostRetentionAction",
                table: "Societies",
                type: "character varying(40)",
                maxLength: 40,
                nullable: false,
                defaultValue: "Anonymise");

            migrationBuilder.AddColumn<DateTime>(
                name: "RetentionPurgedAtUtc",
                table: "Packages",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Packages_SocietyId_RetentionPurgedAtUtc",
                table: "Packages",
                columns: new[] { "SocietyId", "RetentionPurgedAtUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Packages_SocietyId_RetentionPurgedAtUtc",
                table: "Packages");

            migrationBuilder.DropColumn(
                name: "RetentionPurgedAtUtc",
                table: "Packages");

            migrationBuilder.DropColumn(
                name: "DeliveredPackagePostRetentionAction",
                table: "Societies");

            migrationBuilder.DropColumn(
                name: "DeliveredPackageRetentionMonths",
                table: "Societies");
        }
    }
}
