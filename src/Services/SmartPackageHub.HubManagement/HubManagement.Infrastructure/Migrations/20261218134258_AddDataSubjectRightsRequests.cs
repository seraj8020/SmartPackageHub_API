using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HubManagement.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddDataSubjectRightsRequests : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "DataSubjectRightsRequests",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ResidentId = table.Column<Guid>(type: "uuid", nullable: false),
                    SocietyId = table.Column<Guid>(type: "uuid", nullable: false),
                    RequestType = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    Status = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    Detail = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    RequestPayloadJson = table.Column<string>(type: "character varying(8000)", maxLength: 8000, nullable: true),
                    RequestedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    StartedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    CompletedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    SlaDueAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    SlaPausedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    SlaResumedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    SlaPausedTotalMinutes = table.Column<int>(type: "integer", nullable: false),
                    DecidedByUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    DecidedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    DecisionNote = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    AdminNotes = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    LinkedErasureRequestId = table.Column<Guid>(type: "uuid", nullable: true),
                    AccessExportJson = table.Column<string>(type: "text", nullable: true),
                    AccessExportGeneratedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DataSubjectRightsRequests", x => x.Id);
                    table.ForeignKey(
                        name: "FK_DataSubjectRightsRequests_Residents_ResidentId",
                        column: x => x.ResidentId,
                        principalTable: "Residents",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_DataSubjectRightsRequests_Societies_SocietyId",
                        column: x => x.SocietyId,
                        principalTable: "Societies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_DataSubjectRightsRequests_ResidentId_RequestedAtUtc",
                table: "DataSubjectRightsRequests",
                columns: new[] { "ResidentId", "RequestedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_DataSubjectRightsRequests_SocietyId_RequestType_Status",
                table: "DataSubjectRightsRequests",
                columns: new[] { "SocietyId", "RequestType", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_DataSubjectRightsRequests_SocietyId_Status",
                table: "DataSubjectRightsRequests",
                columns: new[] { "SocietyId", "Status" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "DataSubjectRightsRequests");
        }
    }
}
