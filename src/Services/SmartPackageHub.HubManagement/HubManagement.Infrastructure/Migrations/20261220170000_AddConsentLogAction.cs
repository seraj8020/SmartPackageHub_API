using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using SmartPackageHub.HubManagement.Infrastructure;

#nullable disable

namespace HubManagement.Infrastructure.Migrations
{
    [DbContext(typeof(HubDbContext))]
    [Migration("20261220170000_AddConsentLogAction")]
    public partial class AddConsentLogAction : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
                ALTER TABLE "ConsentLogs" ADD COLUMN IF NOT EXISTS "Action" character varying(20) NULL;
                UPDATE "ConsentLogs" SET "Action" = 'Accept' WHERE "Action" IS NULL OR btrim("Action") = '';
                ALTER TABLE "ConsentLogs" ALTER COLUMN "Action" SET DEFAULT 'Accept';
                ALTER TABLE "ConsentLogs" ALTER COLUMN "Action" SET NOT NULL;
                """);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""ALTER TABLE "ConsentLogs" DROP COLUMN IF EXISTS "Action";""");
        }
    }
}
