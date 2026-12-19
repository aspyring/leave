using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Leave.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddLeaveBalances : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "leave_balances",
                columns: table => new
                {
                    employee_id = table.Column<long>(type: "bigint", nullable: false),
                    leave_type_code = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    calendar_year = table.Column<int>(type: "integer", nullable: false),
                    allocated_days = table.Column<decimal>(type: "numeric(5,1)", precision: 5, scale: 1, nullable: false),
                    remaining_days = table.Column<decimal>(type: "numeric(5,1)", precision: 5, scale: 1, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_leave_balances", x => new { x.employee_id, x.leave_type_code, x.calendar_year });
                    table.CheckConstraint("ck_balances_days", "allocated_days <> 'NaN'::numeric AND remaining_days BETWEEN 0 AND allocated_days\nAND mod(allocated_days, 0.5) = 0 AND mod(remaining_days, 0.5) = 0");
                    table.CheckConstraint("ck_balances_year", "calendar_year BETWEEN 1 AND 9999");
                    table.ForeignKey(
                        name: "FK_leave_balances_leave_types_leave_type_code",
                        column: x => x.leave_type_code,
                        principalTable: "leave_types",
                        principalColumn: "code",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_leave_balances_users_employee_id",
                        column: x => x.employee_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_leave_balances_leave_type_code",
                table: "leave_balances",
                column: "leave_type_code");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "leave_balances");
        }
    }
}
