using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using SmartPackageHub.HubManagement.Infrastructure;

#nullable disable

namespace HubManagement.Infrastructure.Migrations
{
    [DbContext(typeof(HubDbContext))]
    [Migration("20261225133000_IndexIntakeConfirmLookups")]
    public partial class IndexIntakeConfirmLookups : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
                CREATE INDEX IF NOT EXISTS "IX_Packages_CourierAwb" ON "Packages" ("CourierAwb");
                CREATE INDEX IF NOT EXISTS "IX_Packages_SphTrackingNumber" ON "Packages" ("SphTrackingNumber");
                CREATE INDEX IF NOT EXISTS "IX_PackageIntakes_ClientRequestId" ON "PackageIntakes" ("ClientRequestId");
                """);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
                DROP INDEX IF EXISTS "IX_Packages_CourierAwb";
                DROP INDEX IF EXISTS "IX_Packages_SphTrackingNumber";
                DROP INDEX IF EXISTS "IX_PackageIntakes_ClientRequestId";
                """);
        }
    }
}
