using QuickCommerce.Application.Caching;
using QuickCommerce.Application.Interfaces;
using QuickCommerce.Domain;

namespace QuickCommerce.Application.Services;

/// <summary>Rules for the category tree: two levels at most, no loops, and a name is used once among its siblings.</summary>
public static class CategoryRules
{
    public const int MaxNameLength = 60;

    /// <summary>Null when the change is fine, otherwise what is wrong. [id] is null for a new category.</summary>
    public static (CatalogAdminStatus Status, string Message)? Check(IReadOnlyList<Category> all, Guid? id, string name, Guid? parentId, Guid? owner = null)
    {
        // What the owner can see: the shared categories, plus its own when it is a store.
        var visible = all.Where(category => category.StoreId is null || category.StoreId == owner).ToArray();
        if (string.IsNullOrWhiteSpace(name) || name.Trim().Length > MaxNameLength)
        {
            return (CatalogAdminStatus.Invalid, $"Name is required and at most {MaxNameLength} characters.");
        }

        if (parentId is { } parent)
        {
            if (parent == id)
            {
                return (CatalogAdminStatus.Invalid, "A category cannot be its own parent.");
            }

            var parentCategory = visible.FirstOrDefault(category => category.Id == parent);
            if (parentCategory is null)
            {
                return (CatalogAdminStatus.Invalid, "Parent category not found.");
            }

            if (parentCategory.ParentCategoryId is not null)
            {
                return (CatalogAdminStatus.Invalid, "Choose a top-level category as the parent; sub-categories go one level deep.");
            }

            if (id is { } own && all.Any(category => category.ParentCategoryId == own))
            {
                return (CatalogAdminStatus.Invalid, "This category has sub-categories, so it cannot become one itself.");
            }
        }

        var clash = visible.Any(category => category.Id != id && category.ParentCategoryId == parentId && string.Equals(category.Name, name.Trim(), StringComparison.OrdinalIgnoreCase));
        return clash ? (CatalogAdminStatus.Conflict, "A category with this name already exists here.") : null;
    }
}

public sealed class CategoryAdminService(ICategoryAdminStore store, ICurrentUserContextResolver contextResolver, ICacheService? cache = null, IImageStore? images = null) : ICategoryAdminService
{
    private const string NotAllowed = "Only an administrator or a store manager can change categories.";

    private async Task<CatalogEditor?> EditorAsync(CancellationToken cancellationToken) =>
        CatalogEditor.From(await contextResolver.ResolveAsync(cancellationToken));

    private static CatalogAdminResult<AdminCategoryResponse> Fail(CatalogAdminStatus status, string message) => CatalogAdminResult<AdminCategoryResponse>.Fail(status, message);

    private static AdminCategoryResponse Map(Category category, int count) => new(category.Id, category.Name, category.ParentCategoryId, category.IsActive, count, category.ImageUrl, category.StoreId);

    public async Task<CatalogAdminResult<IReadOnlyList<AdminCategoryResponse>>> ListAsync(CancellationToken cancellationToken = default)
    {
        if (await EditorAsync(cancellationToken) is not { } editor)
        {
            return CatalogAdminResult<IReadOnlyList<AdminCategoryResponse>>.Fail(CatalogAdminStatus.Forbidden, NotAllowed);
        }

        var rows = await store.ListAsync(cancellationToken);
        return CatalogAdminResult<IReadOnlyList<AdminCategoryResponse>>.Ok(rows.Where(row => editor.CanSee(row.Category.StoreId)).OrderBy(row => row.Category.Name, StringComparer.OrdinalIgnoreCase).Select(row => Map(row.Category, row.ProductCount)).ToArray());
    }

    public async Task<CatalogAdminResult<AdminCategoryResponse>> CreateAsync(SaveCategoryRequest request, CancellationToken cancellationToken = default)
    {
        if (await EditorAsync(cancellationToken) is not { } editor || !editor.TryOwner(request.StoreId, out var owner))
        {
            return Fail(CatalogAdminStatus.Forbidden, NotAllowed);
        }

        var all = (await store.ListAsync(cancellationToken)).Select(row => row.Category).ToArray();
        // An administrator adding under a store's category adds to that store.
        owner ??= all.FirstOrDefault(category => category.Id == request.ParentCategoryId)?.StoreId;
        if (CategoryRules.Check(all, null, request.Name ?? string.Empty, request.ParentCategoryId, owner) is { } problem)
        {
            return Fail(problem.Status, problem.Message);
        }

        var category = new Category { Name = request.Name!.Trim(), ParentCategoryId = request.ParentCategoryId, IsActive = request.IsActive, StoreId = owner };
        await store.AddAsync(category, cancellationToken);
        await ForgetAsync(cancellationToken);
        return CatalogAdminResult<AdminCategoryResponse>.Ok(Map(category, 0));
    }

    public async Task<CatalogAdminResult<AdminCategoryResponse>> UpdateAsync(Guid id, SaveCategoryRequest request, CancellationToken cancellationToken = default)
    {
        if (await EditorAsync(cancellationToken) is not { } editor)
        {
            return Fail(CatalogAdminStatus.Forbidden, NotAllowed);
        }

        var rows = await store.ListAsync(cancellationToken);
        var row = rows.FirstOrDefault(item => item.Category.Id == id);
        if (row.Category is null || !editor.CanSee(row.Category.StoreId))
        {
            return Fail(CatalogAdminStatus.NotFound, "Category not found.");
        }

        if (!editor.CanChange(row.Category.StoreId))
        {
            return Fail(CatalogAdminStatus.Forbidden, CatalogEditor.SharedMessage);
        }

        if (CategoryRules.Check(rows.Select(item => item.Category).ToArray(), id, request.Name ?? string.Empty, request.ParentCategoryId, row.Category.StoreId) is { } problem)
        {
            return Fail(problem.Status, problem.Message);
        }

        var name = request.Name!.Trim();
        var (count, image, owner) = (row.ProductCount, row.Category.ImageUrl, row.Category.StoreId);
        if (!await store.UpdateAsync(id, name, request.ParentCategoryId, request.IsActive, cancellationToken))
        {
            return Fail(CatalogAdminStatus.NotFound, "Category not found.");
        }

        await ForgetAsync(cancellationToken);
        return CatalogAdminResult<AdminCategoryResponse>.Ok(new AdminCategoryResponse(id, name, request.ParentCategoryId, request.IsActive, count, image, owner));
    }

    /// <summary>The category, when the caller may change it; otherwise why not.</summary>
    private async Task<((Category Category, int ProductCount) Row, CatalogAdminResult<AdminCategoryResponse>? Denied)> ChangeableAsync(Guid id, CancellationToken cancellationToken)
    {
        if (await EditorAsync(cancellationToken) is not { } editor)
        {
            return (default, Fail(CatalogAdminStatus.Forbidden, NotAllowed));
        }

        var row = (await store.ListAsync(cancellationToken)).FirstOrDefault(item => item.Category.Id == id);
        if (row.Category is null || !editor.CanSee(row.Category.StoreId))
        {
            return (default, Fail(CatalogAdminStatus.NotFound, "Category not found."));
        }

        return editor.CanChange(row.Category.StoreId) ? (row, null) : (default, Fail(CatalogAdminStatus.Forbidden, CatalogEditor.SharedMessage));
    }

    public async Task<CatalogAdminResult<AdminCategoryResponse>> SetImageAsync(Guid id, Stream content, long length, CancellationToken cancellationToken = default)
    {
        var (row, denied) = await ChangeableAsync(id, cancellationToken);
        if (denied is not null)
        {
            return denied;
        }

        const string tooBig = "The picture must be 2 MB or smaller.";
        if (length <= 0 || length > CatalogAdminService.MaxImageBytes)
        {
            return CatalogAdminResult<AdminCategoryResponse>.Fail(CatalogAdminStatus.Invalid, tooBig);
        }

        using var buffer = new MemoryStream();
        await content.CopyToAsync(buffer, cancellationToken);
        var bytes = buffer.ToArray();
        var extension = CatalogAdminService.ImageType(bytes);
        if (bytes.Length > CatalogAdminService.MaxImageBytes || extension is null)
        {
            return CatalogAdminResult<AdminCategoryResponse>.Fail(CatalogAdminStatus.Invalid, extension is null ? "Use a JPEG, PNG or WebP picture." : tooBig);
        }

        if (images is null)
        {
            return CatalogAdminResult<AdminCategoryResponse>.Fail(CatalogAdminStatus.NotFound, "Category not found.");
        }

        var path = await images.SaveAsync("categories", $"{id:N}-{Guid.NewGuid():N}", extension, bytes, cancellationToken);
        return await ChangeImageAsync(row.Category, row.ProductCount, path, cancellationToken);
    }

    public async Task<CatalogAdminResult<AdminCategoryResponse>> RemoveImageAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var (row, denied) = await ChangeableAsync(id, cancellationToken);
        return denied ?? await ChangeImageAsync(row.Category, row.ProductCount, null, cancellationToken);
    }

    private async Task<CatalogAdminResult<AdminCategoryResponse>> ChangeImageAsync(Category category, int count, string? path, CancellationToken cancellationToken)
    {
        var (found, previous) = await store.SetImageAsync(category.Id, path, cancellationToken);
        if (images is not null && (found ? previous : path) is { } unused)
        {
            await images.DeleteAsync(unused, cancellationToken);
        }

        if (!found)
        {
            return CatalogAdminResult<AdminCategoryResponse>.Fail(CatalogAdminStatus.NotFound, "Category not found.");
        }

        await ForgetAsync(cancellationToken);
        return CatalogAdminResult<AdminCategoryResponse>.Ok(new AdminCategoryResponse(category.Id, category.Name, category.ParentCategoryId, category.IsActive, count, path, category.StoreId));
    }

    private async Task ForgetAsync(CancellationToken cancellationToken)
    {
        if (cache is not null)
        {
            await cache.RemoveAsync(CatalogCacheKeys.Categories, cancellationToken);
            await cache.RemoveAsync(CatalogCacheKeys.CatalogCategories, cancellationToken);
        }
    }
}
