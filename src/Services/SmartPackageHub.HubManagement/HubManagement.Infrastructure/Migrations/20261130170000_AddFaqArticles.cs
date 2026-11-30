using System;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using SmartPackageHub.HubManagement.Infrastructure;

#nullable disable

namespace HubManagement.Infrastructure.Migrations
{
    /// <inheritdoc />
    [DbContext(typeof(HubDbContext))]
    [Migration("20261130170000_AddFaqArticles")]
    public partial class AddFaqArticles : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "FaqArticles",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Category = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    Question = table.Column<string>(type: "character varying(240)", maxLength: 240, nullable: false),
                    Answer = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false),
                    SortOrder = table.Column<int>(type: "integer", nullable: false),
                    IsPublished = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FaqArticles", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_FaqArticles_Published_Category_SortOrder",
                table: "FaqArticles",
                columns: new[] { "IsPublished", "Category", "SortOrder" });

            migrationBuilder.Sql(
                """
                INSERT INTO "FaqArticles"
                    ("Id", "Category", "Question", "Answer", "SortOrder", "IsPublished", "CreatedAtUtc", "UpdatedAtUtc")
                VALUES
                (gen_random_uuid(), 'Packages',
                 'Where can I see my packages?',
                 'Open the Inbox tab to view packages waiting at the hub. Tap a package for arrival photos, shelf details, and delivery options.',
                 0, TRUE, NOW() AT TIME ZONE 'UTC', NOW() AT TIME ZONE 'UTC'),
                (gen_random_uuid(), 'Packages',
                 'What does Shelved mean?',
                 'Shelved means your package is secured at the society hub and ready for door delivery or counter pickup.',
                 1, TRUE, NOW() AT TIME ZONE 'UTC', NOW() AT TIME ZONE 'UTC'),
                (gen_random_uuid(), 'Door delivery',
                 'How do I book a door delivery slot?',
                 'Open a shelved package, choose Schedule door delivery, pick a day and time window, then save. You can change the schedule later until the package is delivered.',
                 0, TRUE, NOW() AT TIME ZONE 'UTC', NOW() AT TIME ZONE 'UTC'),
                (gen_random_uuid(), 'Door delivery',
                 'Can I change my delivery slot after booking?',
                 'Yes. Reopen Schedule door delivery on the package, choose another available window, and save. Previous schedules are kept in the package schedule history.',
                 1, TRUE, NOW() AT TIME ZONE 'UTC', NOW() AT TIME ZONE 'UTC'),
                (gen_random_uuid(), 'Pickup',
                 'How does OTP pickup work?',
                 'When a runner arrives, open the package and share the pickup OTP shown in the app. Staff verify the code before handing over the parcel.',
                 0, TRUE, NOW() AT TIME ZONE 'UTC', NOW() AT TIME ZONE 'UTC'),
                (gen_random_uuid(), 'Vacation hold',
                 'What happens during a vacation hold?',
                 'Packages stay at the hub and door delivery is paused for the hold dates. You can still choose counter pickup or end the hold early from Vacation.',
                 0, TRUE, NOW() AT TIME ZONE 'UTC', NOW() AT TIME ZONE 'UTC'),
                (gen_random_uuid(), 'Account',
                 'How do I update my flat or tower details?',
                 'Ask your society admin to update your resident profile. Incorrect flat details can delay door delivery routing.',
                 0, TRUE, NOW() AT TIME ZONE 'UTC', NOW() AT TIME ZONE 'UTC'),
                (gen_random_uuid(), 'Support',
                 'When should I raise a support ticket?',
                 'Check FAQs first for common questions. Raise a ticket if your package is missing, OTP fails, or you need help that is not covered here.',
                 0, TRUE, NOW() AT TIME ZONE 'UTC', NOW() AT TIME ZONE 'UTC');
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "FaqArticles");
        }
    }
}
