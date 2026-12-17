using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using SmartPackageHub.HubManagement.Infrastructure;

#nullable disable

namespace HubManagement.Infrastructure.Migrations;

[DbContext(typeof(HubDbContext))]
[Migration("20261214150000_AddResidentErasureRetention")]
public sealed class AddResidentErasureRetention : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<DateTime>("RetentionStartedAtUtc", "ResidentErasureRequests", type: "timestamp with time zone", nullable: true);
        migrationBuilder.AddColumn<DateTime>("RetentionEndsAtUtc", "ResidentErasureRequests", type: "timestamp with time zone", nullable: true);
        migrationBuilder.CreateIndex("IX_ResidentErasureRequests_Status_RetentionEndsAtUtc", "ResidentErasureRequests", new[] { "Status", "RetentionEndsAtUtc" });
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex("IX_ResidentErasureRequests_Status_RetentionEndsAtUtc", "ResidentErasureRequests");
        migrationBuilder.DropColumn("RetentionStartedAtUtc", "ResidentErasureRequests");
        migrationBuilder.DropColumn("RetentionEndsAtUtc", "ResidentErasureRequests");
    }
}
