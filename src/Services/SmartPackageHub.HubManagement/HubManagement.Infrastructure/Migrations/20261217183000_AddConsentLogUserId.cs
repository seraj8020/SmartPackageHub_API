using System;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using SmartPackageHub.HubManagement.Infrastructure;

#nullable disable

namespace HubManagement.Infrastructure.Migrations
{
    /// <inheritdoc />
    [DbContext(typeof(HubDbContext))]
    [Migration("20261217183000_AddConsentLogUserId")]
    public partial class AddConsentLogUserId : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Dev DB may already have UserId (added outside EF). Keep this idempotent.
            migrationBuilder.Sql(
                """
                DO $$
                BEGIN
                    IF NOT EXISTS (
                        SELECT 1
                        FROM information_schema.columns
                        WHERE table_schema = 'public'
                          AND table_name = 'ConsentLogs'
                          AND column_name = 'UserId'
                    ) THEN
                        ALTER TABLE "ConsentLogs" ADD COLUMN "UserId" uuid NULL;
                    END IF;
                END $$;

                UPDATE "ConsentLogs" AS cl
                SET "UserId" = r."UserId"
                FROM "Residents" AS r
                WHERE cl."ResidentId" = r."Id"
                  AND cl."UserId" IS NULL;

                ALTER TABLE "ConsentLogs" ALTER COLUMN "UserId" SET NOT NULL;

                DO $$
                BEGIN
                    IF NOT EXISTS (
                        SELECT 1 FROM pg_constraint WHERE conname = 'FK_ConsentLogs_Users_UserId'
                    ) THEN
                        ALTER TABLE "ConsentLogs"
                            ADD CONSTRAINT "FK_ConsentLogs_Users_UserId"
                            FOREIGN KEY ("UserId") REFERENCES "Users" ("Id") ON DELETE CASCADE;
                    END IF;
                END $$;

                CREATE INDEX IF NOT EXISTS "IX_ConsentLogs_UserId" ON "ConsentLogs" ("UserId");
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
                ALTER TABLE "ConsentLogs" DROP CONSTRAINT IF EXISTS "FK_ConsentLogs_Users_UserId";
                DROP INDEX IF EXISTS "IX_ConsentLogs_UserId";
                ALTER TABLE "ConsentLogs" DROP COLUMN IF EXISTS "UserId";
                """);
        }
    }
}
