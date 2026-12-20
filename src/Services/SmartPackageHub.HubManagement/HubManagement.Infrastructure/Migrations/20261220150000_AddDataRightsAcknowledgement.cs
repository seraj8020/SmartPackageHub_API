using System;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using SmartPackageHub.HubManagement.Infrastructure;

#nullable disable

namespace HubManagement.Infrastructure.Migrations
{
    /// <inheritdoc />
    [DbContext(typeof(HubDbContext))]
    [Migration("20261220150000_AddDataRightsAcknowledgement")]
    public partial class AddDataRightsAcknowledgement : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "AcknowledgeDueAtUtc",
                table: "DataSubjectRightsRequests",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "AcknowledgedAtUtc",
                table: "DataSubjectRightsRequests",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Outcome",
                table: "DataSubjectRightsRequests",
                type: "character varying(40)",
                maxLength: 40,
                nullable: true);

            migrationBuilder.Sql(
                """
                UPDATE "DataSubjectRightsRequests"
                SET "AcknowledgedAtUtc" = COALESCE("StartedAtUtc", "CompletedAtUtc", "DecidedAtUtc")
                WHERE "AcknowledgedAtUtc" IS NULL
                  AND ("StartedAtUtc" IS NOT NULL OR "Status" IN ('InProgress', 'Done', 'Rejected'));

                UPDATE "DataSubjectRightsRequests"
                SET "Outcome" = CASE
                    WHEN "Status" = 'Rejected' THEN 'Rejected'
                    WHEN "Status" = 'Done' AND "RequestType" = 'Access' THEN 'ExportDelivered'
                    WHEN "Status" = 'Done' AND "RequestType" = 'Erasure' THEN 'Erased'
                    WHEN "Status" = 'Done' THEN 'Corrected'
                    ELSE "Outcome"
                END
                WHERE "Outcome" IS NULL
                  AND "Status" IN ('Done', 'Rejected');
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(name: "AcknowledgeDueAtUtc", table: "DataSubjectRightsRequests");
            migrationBuilder.DropColumn(name: "AcknowledgedAtUtc", table: "DataSubjectRightsRequests");
            migrationBuilder.DropColumn(name: "Outcome", table: "DataSubjectRightsRequests");
        }
    }
}
