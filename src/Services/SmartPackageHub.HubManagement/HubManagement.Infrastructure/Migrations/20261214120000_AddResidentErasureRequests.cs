using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using SmartPackageHub.HubManagement.Infrastructure;

#nullable disable

namespace HubManagement.Infrastructure.Migrations;

[DbContext(typeof(HubDbContext))]
[Migration("20261214120000_AddResidentErasureRequests")]
public partial class AddResidentErasureRequests : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<bool>(name: "IsOffboarded", table: "Societies", type: "boolean", nullable: false, defaultValue: false);
        migrationBuilder.CreateTable(
            name: "ResidentErasureRequests",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                ResidentId = table.Column<Guid>(type: "uuid", nullable: false),
                SocietyId = table.Column<Guid>(type: "uuid", nullable: false),
                Status = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                SocietyApprovalRequired = table.Column<bool>(type: "boolean", nullable: false),
                ExemptionReason = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                RequestedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                ApprovalRequestedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                ApprovalDecidedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                DecidedByUserId = table.Column<Guid>(type: "uuid", nullable: true),
                DecisionReason = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                SlaPausedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                SlaResumedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                CompletedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ResidentErasureRequests", x => x.Id);
                table.ForeignKey("FK_ResidentErasureRequests_Residents_ResidentId", x => x.ResidentId, "Residents", "Id", onDelete: ReferentialAction.Restrict);
                table.ForeignKey("FK_ResidentErasureRequests_Societies_SocietyId", x => x.SocietyId, "Societies", "Id", onDelete: ReferentialAction.Restrict);
            });
        migrationBuilder.CreateIndex("IX_ResidentErasureRequests_ResidentId_RequestedAtUtc", "ResidentErasureRequests", new[] { "ResidentId", "RequestedAtUtc" });
        migrationBuilder.CreateIndex("IX_ResidentErasureRequests_SocietyId_Status_RequestedAtUtc", "ResidentErasureRequests", new[] { "SocietyId", "Status", "RequestedAtUtc" });
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable("ResidentErasureRequests");
        migrationBuilder.DropColumn(name: "IsOffboarded", table: "Societies");
    }
}
