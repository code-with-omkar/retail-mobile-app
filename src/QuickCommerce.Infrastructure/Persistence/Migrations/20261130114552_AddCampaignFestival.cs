using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace QuickCommerce.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddCampaignFestival : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "FestivalId",
                table: "Campaigns",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Campaigns_FestivalId",
                table: "Campaigns",
                column: "FestivalId");

            migrationBuilder.AddForeignKey(
                name: "FK_Campaigns_Festivals_FestivalId",
                table: "Campaigns",
                column: "FestivalId",
                principalTable: "Festivals",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Campaigns_Festivals_FestivalId",
                table: "Campaigns");

            migrationBuilder.DropIndex(
                name: "IX_Campaigns_FestivalId",
                table: "Campaigns");

            migrationBuilder.DropColumn(
                name: "FestivalId",
                table: "Campaigns");
        }
    }
}
