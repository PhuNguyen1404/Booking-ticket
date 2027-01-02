using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CinemaBooking.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddCatalogVisibility : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Edited by hand: rows that already exist must stay visible. The model has no HasDefaultValue on
            // purpose, because EF would then leave out an explicit false on insert.
            migrationBuilder.AddColumn<bool>(
                name: "IsActive",
                table: "Showtimes",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsActive",
                table: "Movies",
                type: "bit",
                nullable: false,
                defaultValue: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "IsActive",
                table: "Showtimes");

            migrationBuilder.DropColumn(
                name: "IsActive",
                table: "Movies");
        }
    }
}
