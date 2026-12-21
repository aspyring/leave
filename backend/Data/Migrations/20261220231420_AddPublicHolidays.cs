using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Leave.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddPublicHolidays : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Add reference data separately from saved charges. Startup seeds the table under the migration lock.
            migrationBuilder.CreateTable(
                name: "public_holidays",
                columns: table => new
                {
                    holiday_date = table.Column<DateOnly>(type: "date", nullable: false),
                    name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_public_holidays", x => x.holiday_date);
                    table.CheckConstraint("ck_public_holidays_name", "name ~ '[^[:space:]]'");
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "public_holidays");
        }
    }
}
