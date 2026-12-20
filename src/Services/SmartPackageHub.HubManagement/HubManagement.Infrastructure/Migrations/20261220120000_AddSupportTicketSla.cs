using System;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using SmartPackageHub.HubManagement.Infrastructure;

#nullable disable

namespace HubManagement.Infrastructure.Migrations
{
    /// <inheritdoc />
    [DbContext(typeof(HubDbContext))]
    [Migration("20261220120000_AddSupportTicketSla")]
    public partial class AddSupportTicketSla : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Priority",
                table: "SupportRequests",
                type: "character varying(8)",
                maxLength: 8,
                nullable: false,
                defaultValue: "P2");

            migrationBuilder.AddColumn<string>(
                name: "SlaKind",
                table: "SupportRequests",
                type: "character varying(16)",
                maxLength: 16,
                nullable: false,
                defaultValue: "Support");

            migrationBuilder.AddColumn<DateTime>(
                name: "FirstResponseDueAtUtc",
                table: "SupportRequests",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ResolutionDueAtUtc",
                table: "SupportRequests",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "FirstRespondedAtUtc",
                table: "SupportRequests",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ResolvedAtUtc",
                table: "SupportRequests",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "LinkedRightsRequestId",
                table: "SupportRequests",
                type: "uuid",
                nullable: true);

            migrationBuilder.Sql(
                """
                UPDATE "SupportRequests"
                SET "Priority" = CASE
                    WHEN "Urgency" = 'High' THEN 'P1'
                    WHEN "Urgency" = 'Low' THEN 'P3'
                    ELSE 'P2'
                END;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(name: "Priority", table: "SupportRequests");
            migrationBuilder.DropColumn(name: "SlaKind", table: "SupportRequests");
            migrationBuilder.DropColumn(name: "FirstResponseDueAtUtc", table: "SupportRequests");
            migrationBuilder.DropColumn(name: "ResolutionDueAtUtc", table: "SupportRequests");
            migrationBuilder.DropColumn(name: "FirstRespondedAtUtc", table: "SupportRequests");
            migrationBuilder.DropColumn(name: "ResolvedAtUtc", table: "SupportRequests");
            migrationBuilder.DropColumn(name: "LinkedRightsRequestId", table: "SupportRequests");
        }
    }
}
