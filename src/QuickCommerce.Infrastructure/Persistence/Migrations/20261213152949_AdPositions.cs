using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace QuickCommerce.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AdPositions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Ads_Placement",
                table: "Ads");

            // Ads used one key per screen (home, cart ...); now each is a screen and a position, and the old ones were all at the top.
            migrationBuilder.Sql("UPDATE [Ads] SET [Placement] = [Placement] + '_top' WHERE [Placement] IN ('home', 'categories', 'search', 'cart', 'order', 'product')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Ads_Placement",
                table: "Ads",
                sql: "[Placement] IN ('home_top','home_middle','home_bottom','categories_top','categories_middle','categories_bottom','search_top','search_middle','search_bottom','cart_top','cart_middle','cart_bottom','order_top','order_middle','order_bottom','product_top','product_middle','product_bottom','orders_top','orders_middle','orders_bottom','saved_top','saved_middle','saved_bottom','profile_top','profile_middle','profile_bottom')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Ads_Placement",
                table: "Ads");

            migrationBuilder.Sql("UPDATE [Ads] SET [Placement] = LEFT([Placement], LEN([Placement]) - 4) WHERE [Placement] IN ('home_top', 'categories_top', 'search_top', 'cart_top', 'order_top', 'product_top')");
            // Places that did not exist before cannot be kept.
            migrationBuilder.Sql("DELETE FROM [Ads] WHERE [Placement] NOT IN ('home', 'home_middle', 'categories', 'search', 'cart', 'order', 'product')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Ads_Placement",
                table: "Ads",
                sql: "[Placement] IN ('home','home_middle','categories','search','cart','order','product')");
        }
    }
}
