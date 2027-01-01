using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CinemaBooking.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddMovieDetails : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "Description",
                table: "Movies",
                type: "nvarchar(max)",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(2000)",
                oldMaxLength: 2000,
                oldNullable: true);

            // Edited by hand: EF cannot know that the old plain text becomes the Synopsis of the JSON description.
            // SQLite dev databases are built with EnsureCreated, so they never run this migration.
            migrationBuilder.Sql(
                """
                UPDATE Movies SET Description = (SELECT ISNULL(Description, N'') AS Synopsis, N'' AS Tagline, JSON_QUERY(N'[]') AS Themes, JSON_QUERY(N'[]') AS Highlights FOR JSON PATH, WITHOUT_ARRAY_WRAPPER) WHERE Description IS NOT NULL AND ISJSON(Description) = 0;
                """);

            migrationBuilder.AddColumn<string>(
                name: "Director",
                table: "Movies",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "ImdbRating",
                table: "Movies",
                type: "decimal(3,1)",
                precision: 3,
                scale: 1,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "OriginalTitle",
                table: "Movies",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ReleaseYear",
                table: "Movies",
                type: "int",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "MovieCastMembers",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    MovieId = table.Column<int>(type: "int", nullable: false),
                    ActorName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    CharacterName = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    CharacterDescription = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    BillingOrder = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MovieCastMembers", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MovieCastMembers_Movies_MovieId",
                        column: x => x.MovieId,
                        principalTable: "Movies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_MovieCastMembers_MovieId_BillingOrder",
                table: "MovieCastMembers",
                columns: new[] { "MovieId", "BillingOrder" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "MovieCastMembers");

            migrationBuilder.DropColumn(
                name: "Director",
                table: "Movies");

            migrationBuilder.DropColumn(
                name: "ImdbRating",
                table: "Movies");

            migrationBuilder.DropColumn(
                name: "OriginalTitle",
                table: "Movies");

            migrationBuilder.DropColumn(
                name: "ReleaseYear",
                table: "Movies");

            // Edited by hand: only the synopsis fits the old column, so it is taken out before the column shrinks.
            migrationBuilder.Sql(
                "UPDATE Movies SET Description = LEFT(JSON_VALUE(Description, '$.Synopsis'), 2000) WHERE ISJSON(Description) = 1;");

            migrationBuilder.AlterColumn<string>(
                name: "Description",
                table: "Movies",
                type: "nvarchar(2000)",
                maxLength: 2000,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)",
                oldNullable: true);
        }
    }
}
