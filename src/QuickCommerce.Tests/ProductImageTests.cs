using QuickCommerce.Application.Services;
using QuickCommerce.Domain;
using Xunit;

namespace QuickCommerce.Tests;

/// <summary>A product without a picture borrows one, so a store does not have to upload a picture for every product it adds.</summary>
public sealed class ProductImageTests
{
    private static readonly Guid Veg = Guid.NewGuid(), Tomatoes = Guid.NewGuid();

    private static Product Item(string name, Guid category, string? image = null) =>
        new() { Sku = name, Name = name, Description = "d", UnitOfMeasure = "1 kg", CategoryId = category, ImageUrl = image };

    private static ImageLibrary Library(Dictionary<string, string>? byName = null, string? vegImage = null, string? tomatoImage = null) => new(
        byName ?? [],
        new Dictionary<Guid, (Guid?, string?)> { [Veg] = (null, vegImage), [Tomatoes] = (Veg, tomatoImage) });

    [Fact]
    public void The_products_own_picture_always_wins() =>
        Assert.Equal("/media/own.jpg", ProductImages.Pick(Item("Tomato", Tomatoes, "/media/own.jpg"), Library(new() { ["tomato"] = "/media/other.jpg" }, "/media/veg.jpg")));

    [Fact]
    public void A_product_with_the_same_name_lends_its_picture_whatever_the_case_or_spacing() =>
        Assert.Equal("/media/tomato.jpg", ProductImages.Pick(Item("  TOMATO ", Tomatoes), Library(new() { ["tomato"] = "/media/tomato.jpg" }, "/media/veg.jpg")));

    [Fact]
    public void Without_one_the_category_picture_is_used_then_the_one_above_it()
    {
        Assert.Equal("/media/tomatoes.jpg", ProductImages.Pick(Item("Cherry", Tomatoes), Library(vegImage: "/media/veg.jpg", tomatoImage: "/media/tomatoes.jpg")));
        Assert.Equal("/media/veg.jpg", ProductImages.Pick(Item("Cherry", Tomatoes), Library(vegImage: "/media/veg.jpg")));
    }

    [Fact]
    public void With_nothing_to_borrow_there_is_no_picture() =>
        Assert.Null(ProductImages.Pick(Item("Cherry", Tomatoes), Library()));

    [Fact]
    public async Task The_catalogue_shows_the_borrowed_picture_to_customers_but_leaves_the_stored_product_alone()
    {
        var store = new QuickCommerce.Infrastructure.InMemoryCommerceStore();
        var category = new Category { Name = "Vegetables", ImageUrl = "/media/veg.jpg" };
        var withPicture = Item("Onion", category.Id, "/media/onion.jpg");
        var bare = Item("Onion", category.Id);
        var other = Item("Salt", category.Id);
        store.Categories.Add(category);
        store.Products.AddRange([withPicture, bare, other]);

        var library = await store.GetImageLibraryAsync([bare, other]);

        Assert.Equal("/media/onion.jpg", ProductImages.Pick(bare, library));
        Assert.Equal("/media/veg.jpg", ProductImages.Pick(other, library));
        Assert.Null(bare.ImageUrl);
    }
}
