using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Leave.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class InitialLeaveSchema : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "leave_types",
                columns: table => new
                {
                    code = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    display_name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_leave_types", x => x.code);
                });

            migrationBuilder.CreateTable(
                name: "users",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    email = table.Column<string>(type: "character varying(254)", maxLength: 254, nullable: false),
                    display_name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    password_hash = table.Column<string>(type: "text", nullable: false),
                    role = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_users", x => x.id);
                    table.CheckConstraint("ck_users_email", "email <> '' AND email = lower(email) AND email !~ '^[[:space:]]|[[:space:]]$'");
                    table.CheckConstraint("ck_users_role", "role IN ('Employee', 'Manager')");
                });

            migrationBuilder.CreateTable(
                name: "leave_requests",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    employee_id = table.Column<long>(type: "bigint", nullable: false),
                    leave_type_code = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    start_date = table.Column<DateOnly>(type: "date", nullable: false),
                    end_date = table.Column<DateOnly>(type: "date", nullable: false),
                    day_part = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    days_taken = table.Column<decimal>(type: "numeric(5,1)", precision: 5, scale: 1, nullable: false),
                    status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    decided_by_id = table.Column<long>(type: "bigint", nullable: true),
                    decided_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    rejection_reason = table.Column<string>(type: "text", nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    version = table.Column<int>(type: "integer", nullable: false, defaultValue: 1)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_leave_requests", x => x.id);
                    table.CheckConstraint("ck_requests_dates", "start_date <= end_date AND extract(year from start_date) = extract(year from end_date)");
                    table.CheckConstraint("ck_requests_decision", "(status IN ('Pending', 'Cancelled') AND decided_by_id IS NULL AND decided_at IS NULL)\nOR (status IN ('Approved', 'Rejected') AND decided_by_id IS NOT NULL AND decided_at IS NOT NULL)");
                    table.CheckConstraint("ck_requests_duration", "days_taken > 0 AND days_taken <> 'NaN'::numeric AND (\n    (day_part = 'FullDay' AND days_taken = trunc(days_taken))\n    OR (day_part IN ('Morning', 'Afternoon') AND start_date = end_date AND days_taken = 0.5)\n)");
                    table.CheckConstraint("ck_requests_rejection_reason", "(status = 'Rejected' AND rejection_reason IS NOT NULL AND rejection_reason ~ '[^[:space:]]')\nOR (status <> 'Rejected' AND rejection_reason IS NULL)");
                    table.CheckConstraint("ck_requests_version", "version > 0");
                    table.ForeignKey(
                        name: "FK_leave_requests_leave_types_leave_type_code",
                        column: x => x.leave_type_code,
                        principalTable: "leave_types",
                        principalColumn: "code",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_leave_requests_users_decided_by_id",
                        column: x => x.decided_by_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_leave_requests_users_employee_id",
                        column: x => x.employee_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_leave_requests_decided_by_id",
                table: "leave_requests",
                column: "decided_by_id");

            migrationBuilder.CreateIndex(
                name: "IX_leave_requests_leave_type_code",
                table: "leave_requests",
                column: "leave_type_code");

            migrationBuilder.CreateIndex(
                name: "ix_requests_employee_history",
                table: "leave_requests",
                columns: new[] { "employee_id", "created_at" });

            migrationBuilder.CreateIndex(
                name: "ix_requests_overlap",
                table: "leave_requests",
                columns: new[] { "employee_id", "status", "start_date", "end_date" });

            migrationBuilder.CreateIndex(
                name: "ix_requests_status_created",
                table: "leave_requests",
                columns: new[] { "status", "created_at" });

            migrationBuilder.CreateIndex(
                name: "IX_users_email",
                table: "users",
                column: "email",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "leave_requests");

            migrationBuilder.DropTable(
                name: "leave_types");

            migrationBuilder.DropTable(
                name: "users");
        }
    }
}
