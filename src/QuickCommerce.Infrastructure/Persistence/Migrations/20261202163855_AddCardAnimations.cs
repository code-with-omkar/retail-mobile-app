using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace QuickCommerce.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddCardAnimations : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "CardAnimationColor",
                table: "Campaigns",
                type: "nvarchar(7)",
                maxLength: 7,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CardAnimationUrl",
                table: "Campaigns",
                type: "nvarchar(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "AnimationColor",
                table: "Ads",
                type: "nvarchar(7)",
                maxLength: 7,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "AnimationUrl",
                table: "Ads",
                type: "nvarchar(300)",
                maxLength: 300,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CardAnimationColor",
                table: "Campaigns");

            migrationBuilder.DropColumn(
                name: "CardAnimationUrl",
                table: "Campaigns");

            migrationBuilder.DropColumn(
                name: "AnimationColor",
                table: "Ads");

            migrationBuilder.DropColumn(
                name: "AnimationUrl",
                table: "Ads");
        }
    }
}
