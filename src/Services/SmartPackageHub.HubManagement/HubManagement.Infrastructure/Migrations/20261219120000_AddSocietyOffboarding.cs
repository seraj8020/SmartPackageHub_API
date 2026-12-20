using System;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using SmartPackageHub.HubManagement.Infrastructure;

#nullable disable

namespace HubManagement.Infrastructure.Migrations
{
    /// <inheritdoc />
    [DbContext(typeof(HubDbContext))]
    [Migration("20261219120000_AddSocietyOffboarding")]
    public partial class AddSocietyOffboarding : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "OffboardCoolOffDays",
                table: "Societies",
                type: "integer",
                nullable: false,
                defaultValue: 60);

            migrationBuilder.AddColumn<Guid>(
                name: "ExportPackId",
                table: "Societies",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ExportGeneratedAtUtc",
                table: "Societies",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "CoolOffStartedAtUtc",
                table: "Societies",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "CoolOffEndsAtUtc",
                table: "Societies",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "CoolOffStartedByUserId",
                table: "Societies",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "WipedAtUtc",
                table: "Societies",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "WipedByUserId",
                table: "Societies",
                type: "uuid",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(name: "OffboardCoolOffDays", table: "Societies");
            migrationBuilder.DropColumn(name: "ExportPackId", table: "Societies");
            migrationBuilder.DropColumn(name: "ExportGeneratedAtUtc", table: "Societies");
            migrationBuilder.DropColumn(name: "CoolOffStartedAtUtc", table: "Societies");
            migrationBuilder.DropColumn(name: "CoolOffEndsAtUtc", table: "Societies");
            migrationBuilder.DropColumn(name: "CoolOffStartedByUserId", table: "Societies");
            migrationBuilder.DropColumn(name: "WipedAtUtc", table: "Societies");
            migrationBuilder.DropColumn(name: "WipedByUserId", table: "Societies");
        }
    }
}
