using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace QuickCommerce.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddAnimations : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "HeaderAnimationColor",
                table: "Festivals",
                type: "nvarchar(7)",
                maxLength: 7,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "HeaderAnimationUrl",
                table: "Festivals",
                type: "nvarchar(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "WelcomeAnimationColor",
                table: "Festivals",
                type: "nvarchar(7)",
                maxLength: 7,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "WelcomeAnimationUrl",
                table: "Festivals",
                type: "nvarchar(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "WelcomeAnimationColor",
                table: "Campaigns",
                type: "nvarchar(7)",
                maxLength: 7,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "WelcomeAnimationUrl",
                table: "Campaigns",
                type: "nvarchar(300)",
                maxLength: 300,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "HeaderAnimationColor",
                table: "Festivals");

            migrationBuilder.DropColumn(
                name: "HeaderAnimationUrl",
                table: "Festivals");

            migrationBuilder.DropColumn(
                name: "WelcomeAnimationColor",
                table: "Festivals");

            migrationBuilder.DropColumn(
                name: "WelcomeAnimationUrl",
                table: "Festivals");

            migrationBuilder.DropColumn(
                name: "WelcomeAnimationColor",
                table: "Campaigns");

            migrationBuilder.DropColumn(
                name: "WelcomeAnimationUrl",
                table: "Campaigns");
        }
    }
}
