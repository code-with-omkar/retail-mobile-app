using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace QuickCommerce.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class HomeSectionsForEveryone : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_HomeSections_StoreId_Key",
                table: "HomeSections");

            migrationBuilder.AlterColumn<Guid>(
                name: "StoreId",
                table: "HomeSections",
                type: "uniqueidentifier",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uniqueidentifier");

            migrationBuilder.CreateIndex(
                name: "IX_HomeSections_StoreId_Key",
                table: "HomeSections",
                columns: new[] { "StoreId", "Key" },
                unique: true,
                filter: "[StoreId] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_HomeSections_StoreId_Key",
                table: "HomeSections");

            migrationBuilder.AlterColumn<Guid>(
                name: "StoreId",
                table: "HomeSections",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                oldClrType: typeof(Guid),
                oldType: "uniqueidentifier",
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_HomeSections_StoreId_Key",
                table: "HomeSections",
                columns: new[] { "StoreId", "Key" },
                unique: true);
        }
    }
}
