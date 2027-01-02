using QuickCommerce.Domain;

namespace QuickCommerce.Application.Services;

/// <summary>
/// What the store has to offer a product that has no picture of its own: the pictures other products carry under the same name, and the
/// pictures of its category and the category above it.
/// </summary>
/// <param name="ByName">Lower-case product name to a picture another product with that name has.</param>
/// <param name="Categories">Category id to its parent and its own picture.</param>
public sealed record ImageLibrary(IReadOnlyDictionary<string, string> ByName, IReadOnlyDictionary<Guid, (Guid? Parent, string? Image)> Categories)
{
    public static ImageLibrary Empty { get; } = new(new Dictionary<string, string>(), new Dictionary<Guid, (Guid?, string?)>());
}

/// <summary>
/// The default picture of a product that has none, so a store does not have to upload one for every product it adds: the picture of a product
/// with the same name, else the picture of its category, else the category above. The product's own picture always wins.
/// </summary>
public static class ProductImages
{
    public static string Key(string name) => name.Trim().ToLowerInvariant();

    public static string? Pick(Product product, ImageLibrary library)
    {
        if (!string.IsNullOrWhiteSpace(product.ImageUrl))
        {
            return product.ImageUrl;
        }

        if (library.ByName.TryGetValue(Key(product.Name), out var same))
        {
            return same;
        }

        var id = (Guid?)product.CategoryId;
        for (var depth = 0; id is { } current && depth < 3 && library.Categories.TryGetValue(current, out var category); depth++)
        {
            if (!string.IsNullOrWhiteSpace(category.Image))
            {
                return category.Image;
            }

            id = category.Parent;
        }

        return null;
    }
}
