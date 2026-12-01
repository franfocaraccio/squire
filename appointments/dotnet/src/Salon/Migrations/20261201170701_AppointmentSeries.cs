using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Salon.Migrations
{
    /// <inheritdoc />
    public partial class AppointmentSeries : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterDatabase()
                .Annotation("Npgsql:Enum:appointment_status", "booked,cancelled")
                .Annotation("Npgsql:PostgresExtension:btree_gist", ",,")
                .OldAnnotation("Npgsql:Enum:appointment_status", "booked,cancelled");

            migrationBuilder.AddColumn<Guid>(
                name: "series_id",
                table: "appointments",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "appointment_series",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    shop_id = table.Column<Guid>(type: "uuid", nullable: false),
                    staff_id = table.Column<Guid>(type: "uuid", nullable: false),
                    service_id = table.Column<Guid>(type: "uuid", nullable: false),
                    customer_name = table.Column<string>(type: "text", nullable: false),
                    customer_phone = table.Column<string>(type: "text", nullable: false),
                    every_weeks = table.Column<int>(type: "integer", nullable: false),
                    count = table.Column<int>(type: "integer", nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamp(3) with time zone", precision: 3, nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_appointment_series", x => x.id);
                    table.ForeignKey(
                        name: "fk_appointment_series_services_service_id",
                        column: x => x.service_id,
                        principalTable: "services",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_appointment_series_shops_shop_id",
                        column: x => x.shop_id,
                        principalTable: "shops",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_appointment_series_staff_staff_id",
                        column: x => x.staff_id,
                        principalTable: "staff",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_appointments_series_id",
                table: "appointments",
                column: "series_id");

            migrationBuilder.CreateIndex(
                name: "ix_appointment_series_service_id",
                table: "appointment_series",
                column: "service_id");

            migrationBuilder.CreateIndex(
                name: "ix_appointment_series_shop_id",
                table: "appointment_series",
                column: "shop_id");

            migrationBuilder.CreateIndex(
                name: "ix_appointment_series_staff_id",
                table: "appointment_series",
                column: "staff_id");

            migrationBuilder.AddForeignKey(
                name: "fk_appointments_appointment_series_series_id",
                table: "appointments",
                column: "series_id",
                principalTable: "appointment_series",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            // Two booked appointments of the same staff member must never overlap, even under concurrent requests.
            // Ranges are half-open ([start, end)), so back-to-back appointments are allowed. Cancelled rows do not count.
            migrationBuilder.Sql("""
                ALTER TABLE appointments
                ADD CONSTRAINT ex_appointments_staff_no_overlap
                EXCLUDE USING gist (staff_id WITH =, tstzrange(start_at, end_at, '[)') WITH &&)
                WHERE (status = 'booked');
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("ALTER TABLE appointments DROP CONSTRAINT ex_appointments_staff_no_overlap;");

            migrationBuilder.DropForeignKey(
                name: "fk_appointments_appointment_series_series_id",
                table: "appointments");

            migrationBuilder.DropTable(
                name: "appointment_series");

            migrationBuilder.DropIndex(
                name: "ix_appointments_series_id",
                table: "appointments");

            migrationBuilder.DropColumn(
                name: "series_id",
                table: "appointments");

            migrationBuilder.AlterDatabase()
                .Annotation("Npgsql:Enum:appointment_status", "booked,cancelled")
                .OldAnnotation("Npgsql:Enum:appointment_status", "booked,cancelled")
                .OldAnnotation("Npgsql:PostgresExtension:btree_gist", ",,");
        }
    }
}
