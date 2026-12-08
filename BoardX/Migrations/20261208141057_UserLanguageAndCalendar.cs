using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BoardX.Migrations
{
    /// <inheritdoc />
    public partial class UserLanguageAndCalendar : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Calendar",
                table: "Users",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Language",
                table: "Users",
                type: "TEXT",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Calendar",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "Language",
                table: "Users");
        }
    }
}
