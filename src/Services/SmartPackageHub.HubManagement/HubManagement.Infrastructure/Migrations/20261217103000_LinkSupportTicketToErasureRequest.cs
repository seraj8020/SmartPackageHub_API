using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using SmartPackageHub.HubManagement.Infrastructure;

#nullable disable

namespace HubManagement.Infrastructure.Migrations;

[DbContext(typeof(HubDbContext))]
[Migration("20261217103000_LinkSupportTicketToErasureRequest")]
public sealed class LinkSupportTicketToErasureRequest : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<Guid>("SupportRequestId", "ResidentErasureRequests", type: "uuid", nullable: true);
        migrationBuilder.CreateIndex("IX_ResidentErasureRequests_SupportRequestId", "ResidentErasureRequests", "SupportRequestId");
        migrationBuilder.AddForeignKey(
            name: "FK_ResidentErasureRequests_SupportRequests_SupportRequestId",
            table: "ResidentErasureRequests",
            column: "SupportRequestId",
            principalTable: "SupportRequests",
            principalColumn: "Id",
            onDelete: ReferentialAction.SetNull);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey("FK_ResidentErasureRequests_SupportRequests_SupportRequestId", "ResidentErasureRequests");
        migrationBuilder.DropIndex("IX_ResidentErasureRequests_SupportRequestId", "ResidentErasureRequests");
        migrationBuilder.DropColumn("SupportRequestId", "ResidentErasureRequests");
    }
}
