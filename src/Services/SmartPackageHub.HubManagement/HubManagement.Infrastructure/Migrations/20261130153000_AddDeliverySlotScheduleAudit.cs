using System;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using SmartPackageHub.HubManagement.Infrastructure;

#nullable disable

namespace HubManagement.Infrastructure.Migrations
{
    /// <inheritdoc />
    [DbContext(typeof(HubDbContext))]
    [Migration("20261130153000_AddDeliverySlotScheduleAudit")]
    public partial class AddDeliverySlotScheduleAudit : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "CreatedAtUtc",
                table: "DeliverySlots",
                type: "timestamp with time zone",
                nullable: false,
                defaultValue: DateTime.UnixEpoch);

            migrationBuilder.AddColumn<DateTime>(
                name: "CancelledAtUtc",
                table: "DeliverySlots",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SlotKind",
                table: "DeliverySlots",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "booked");

            migrationBuilder.Sql(
                """
                UPDATE "DeliverySlots"
                SET "CreatedAtUtc" = COALESCE("WindowStart", NOW() AT TIME ZONE 'UTC');

                UPDATE "DeliverySlots"
                SET "SlotKind" = CASE
                    WHEN LOWER("Status") = 'default' THEN 'default'
                    WHEN LOWER("Status") = 'cancelled' AND LOWER(COALESCE("Notes", '')) LIKE '%default%' THEN 'default'
                    ELSE 'booked'
                END;

                UPDATE "DeliverySlots"
                SET "CancelledAtUtc" = COALESCE("WindowEnd", NOW() AT TIME ZONE 'UTC')
                WHERE LOWER("Status") = 'cancelled'
                  AND "CancelledAtUtc" IS NULL;
                """);

            migrationBuilder.CreateIndex(
                name: "IX_DeliverySlots_PackageId_CreatedAtUtc",
                table: "DeliverySlots",
                columns: new[] { "PackageId", "CreatedAtUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_DeliverySlots_PackageId_CreatedAtUtc",
                table: "DeliverySlots");

            migrationBuilder.DropColumn(
                name: "SlotKind",
                table: "DeliverySlots");

            migrationBuilder.DropColumn(
                name: "CancelledAtUtc",
                table: "DeliverySlots");

            migrationBuilder.DropColumn(
                name: "CreatedAtUtc",
                table: "DeliverySlots");
        }
    }
}
