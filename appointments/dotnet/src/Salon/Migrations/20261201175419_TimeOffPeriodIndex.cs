using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Salon.Migrations
{
    /// <inheritdoc />
    public partial class TimeOffPeriodIndex : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Lets "time off of these staff members that overlaps these windows" read only the matching rows.
            // The btree on (staff_id, start_at) bounds only the end of the range, so it reads all earlier time off.
            migrationBuilder.Sql("""
                CREATE INDEX ix_time_off_staff_id_period
                ON time_off USING gist (staff_id, tstzrange(start_at, end_at, '[)'));
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP INDEX ix_time_off_staff_id_period;");
        }
    }
}
