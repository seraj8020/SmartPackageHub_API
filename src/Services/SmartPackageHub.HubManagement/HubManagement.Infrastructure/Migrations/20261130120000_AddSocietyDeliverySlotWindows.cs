using System;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using SmartPackageHub.HubManagement.Infrastructure;

#nullable disable

namespace HubManagement.Infrastructure.Migrations
{
    /// <inheritdoc />
    [DbContext(typeof(HubDbContext))]
    [Migration("20261130120000_AddSocietyDeliverySlotWindows")]
    public partial class AddSocietyDeliverySlotWindows : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "SocietyDeliverySlotWindows",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    SocietyId = table.Column<Guid>(type: "uuid", nullable: false),
                    StartTime = table.Column<TimeOnly>(type: "time without time zone", nullable: false),
                    EndTime = table.Column<TimeOnly>(type: "time without time zone", nullable: false),
                    Label = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    Capacity = table.Column<int>(type: "integer", nullable: false, defaultValue: 5),
                    IsDefault = table.Column<bool>(type: "boolean", nullable: false),
                    SortOrder = table.Column<int>(type: "integer", nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SocietyDeliverySlotWindows", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SocietyDeliverySlotWindows_Societies_SocietyId",
                        column: x => x.SocietyId,
                        principalTable: "Societies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_SocietyDeliverySlotWindows_SocietyId_SortOrder",
                table: "SocietyDeliverySlotWindows",
                columns: new[] { "SocietyId", "SortOrder" });

            migrationBuilder.CreateIndex(
                name: "UX_SocietyDeliverySlotWindows_SocietyId_Start_End",
                table: "SocietyDeliverySlotWindows",
                columns: new[] { "SocietyId", "StartTime", "EndTime" },
                unique: true);

            // Seed built-in windows for every existing society (same as previous hardcoded set).
            migrationBuilder.Sql(
                """
                INSERT INTO "SocietyDeliverySlotWindows"
                    ("Id", "SocietyId", "StartTime", "EndTime", "Label", "Capacity", "IsDefault", "SortOrder", "IsActive")
                SELECT gen_random_uuid(), s."Id", TIME '09:00', TIME '12:00', '9-12', 5, FALSE, 0, TRUE
                FROM "Societies" s
                UNION ALL
                SELECT gen_random_uuid(), s."Id", TIME '12:00', TIME '15:00', '12-3', 5, FALSE, 1, TRUE
                FROM "Societies" s
                UNION ALL
                SELECT gen_random_uuid(), s."Id", TIME '15:00', TIME '18:00', '3-6', 5, FALSE, 2, TRUE
                FROM "Societies" s
                UNION ALL
                SELECT gen_random_uuid(), s."Id", TIME '18:00', TIME '21:00', '6-9', 5, TRUE, 3, TRUE
                FROM "Societies" s;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "SocietyDeliverySlotWindows");
        }
    }
}
