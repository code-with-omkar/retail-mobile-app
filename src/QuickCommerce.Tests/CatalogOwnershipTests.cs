using QuickCommerce.Application.DTOs;
using QuickCommerce.Application.Interfaces;
using QuickCommerce.Application.Services;
using QuickCommerce.Domain;
using QuickCommerce.Infrastructure;
using Xunit;

namespace QuickCommerce.Tests;

/// <summary>Categories and products that belong to one store: who may change them, and where they are shown and sold.</summary>
public sealed class CatalogOwnershipTests
{
    private sealed class User : ICurrentUserContextResolver
    {
        public UserContext? Context { get; set; }
        public Task<UserContext?> ResolveAsync(CancellationToken cancellationToken = default) => Task.FromResult(Context);
    }

    private sealed class Categories(InMemoryCommerceStore data) : ICategoryAdminStore
    {
        public Task<IReadOnlyList<(Category Category, int ProductCount)>> ListAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<(Category, int)>>(data.Categories.Select(category => (category, 0)).ToArray());

        public Task AddAsync(Category category, CancellationToken cancellationToken = default) { data.Categories.Add(category); return Task.CompletedTask; }

        public Task<bool> UpdateAsync(Guid id, string name, Guid? parentCategoryId, bool isActive, CancellationToken cancellationToken = default)
        {
            var category = data.Categories.Single(item => item.Id == id);
            category.Name = name;
            category.ParentCategoryId = parentCategoryId;
            category.IsActive = isActive;
            return Task.FromResult(true);
        }

        public Task<(bool Found, string? Previous)> SetImageAsync(Guid id, string? path, CancellationToken cancellationToken = default) => Task.FromResult<(bool, string?)>((true, null));
    }

    private sealed class NoImages : IImageStore
    {
        public Task<string> SaveAsync(string name, string extension, byte[] content, CancellationToken cancellationToken = default) => Task.FromResult("/media/x");
        public Task<string> SaveAsync(string folder, string name, string extension, byte[] content, CancellationToken cancellationToken = default) => Task.FromResult("/media/x");
        public Task DeleteAsync(string? publicPath, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private readonly InMemoryCommerceStore data = InMemoryCommerceStore.CreateSeeded();
    private readonly User user = new();
    private readonly CategoryAdminService categories;
    private readonly CatalogAdminService products;
    private readonly StockService stock;

    private Store A => data.Stores[0];
    private Store B => data.Stores[1];
    private Category Shared => data.Categories.First(category => category.Name == "Vegetables");

    public CatalogOwnershipTests()
    {
        categories = new CategoryAdminService(new Categories(data), user);
        products = new CatalogAdminService(data, user, new NoImages());
        stock = new StockService(data, user);
    }

    private void SignIn(Role role, Store? store = null, StaffCategory? category = null) =>
        user.Context = new UserContext(Guid.NewGuid(), data.Organizations.Single().Id, store?.Id, role, category);

    private void Manager(Store store) => SignIn(Role.StoreStaff, store, StaffCategory.StoreManager);

    private async Task<AdminCategoryResponse> OwnCategoryAsync(Store store, string name = "Bakery")
    {
        Manager(store);
        var made = await categories.CreateAsync(new SaveCategoryRequest(name));
        Assert.Equal(CatalogAdminStatus.Succeeded, made.Status);
        return made.Value!;
    }

    private async Task<AdminProductResponse> OwnProductAsync(Store store, Guid categoryId, string sku = "OWN-1")
    {
        Manager(store);
        var made = await products.CreateAsync(new CreateProductRequest(sku, "Own " + sku, "d", categoryId, "1 pc", 20));
        Assert.Equal(CatalogAdminStatus.Succeeded, made.Status);
        return made.Value!;
    }

    [Fact]
    public async Task A_managers_category_belongs_to_their_store_and_other_managers_do_not_see_it()
    {
        var mine = await OwnCategoryAsync(A);
        Assert.Equal(A.Id, mine.StoreId);
        Assert.Contains((await categories.ListAsync()).Value!, item => item.Id == mine.Id);

        Manager(B);
        Assert.DoesNotContain((await categories.ListAsync()).Value!, item => item.Id == mine.Id);
        Assert.Equal(CatalogAdminStatus.NotFound, (await categories.UpdateAsync(mine.Id, new SaveCategoryRequest("Taken"))).Status);
        // The same name in another store is fine.
        Assert.Equal(CatalogAdminStatus.Succeeded, (await categories.CreateAsync(new SaveCategoryRequest("Bakery"))).Status);
    }

    [Fact]
    public async Task Shared_categories_are_read_only_for_managers_but_can_hold_their_sub_categories()
    {
        Manager(A);
        Assert.Equal(CatalogAdminStatus.Forbidden, (await categories.UpdateAsync(Shared.Id, new SaveCategoryRequest("Renamed"))).Status);
        var child = await categories.CreateAsync(new SaveCategoryRequest("Local greens", Shared.Id));
        Assert.Equal(CatalogAdminStatus.Succeeded, child.Status);
        Assert.Equal(A.Id, child.Value!.StoreId);
        Assert.Equal(CatalogAdminStatus.Conflict, (await categories.CreateAsync(new SaveCategoryRequest("vegetables"))).Status);
    }

    [Fact]
    public async Task Store_employees_cannot_change_the_catalogue_and_a_manager_cannot_use_another_store()
    {
        SignIn(Role.StoreStaff, A, StaffCategory.StoreEmployee);
        Assert.Equal(CatalogAdminStatus.Forbidden, (await categories.CreateAsync(new SaveCategoryRequest("X"))).Status);
        Assert.Equal(CatalogAdminStatus.Forbidden, (await products.CreateAsync(new CreateProductRequest("E-1", "E", "d", Shared.Id, "1 pc", 5))).Status);
        Manager(A);
        Assert.Equal(CatalogAdminStatus.Forbidden, (await categories.CreateAsync(new SaveCategoryRequest("X", StoreId: B.Id))).Status);
        Assert.Equal(CatalogAdminStatus.Forbidden, (await products.CreateAsync(new CreateProductRequest("M-1", "M", "d", Shared.Id, "1 pc", 5, StoreId: B.Id))).Status);
    }

    [Fact]
    public async Task A_managers_product_is_changed_only_by_that_store_and_shared_products_only_by_administrators()
    {
        var mine = await OwnProductAsync(A, Shared.Id);
        Assert.Equal(A.Id, mine.StoreId);
        Assert.Equal(CatalogAdminStatus.Succeeded, (await products.UpdateAsync(mine.Id, new UpdateProductRequest("New name", "d", Shared.Id, "1 pc", true))).Status);

        var shared = data.Products.First(product => product.StoreId is null);
        Assert.Equal(CatalogAdminStatus.Forbidden, (await products.UpdateAsync(shared.Id, new UpdateProductRequest("No", "d", shared.CategoryId, "1 pc", true))).Status);

        Manager(B);
        Assert.Equal(CatalogAdminStatus.NotFound, (await products.UpdateAsync(mine.Id, new UpdateProductRequest("No", "d", Shared.Id, "1 pc", true))).Status);
        Assert.DoesNotContain((await products.ListAsync("New name", 1, 20)).Value!.Items, item => item.Id == mine.Id);

        SignIn(Role.Admin);
        Assert.Contains((await products.ListAsync("New name", 1, 20)).Value!.Items, item => item.Id == mine.Id);
    }

    [Fact]
    public async Task A_stores_product_is_stocked_and_shown_only_in_that_store()
    {
        var category = await OwnCategoryAsync(A);
        var mine = await OwnProductAsync(A, category.Id);
        var variant = mine.Variants.Single().Id;
        Assert.Equal(CatalogAdminStatus.Succeeded, (await stock.SetAsync(null, variant, new SetStockRequest(true, 5))).Status);
        var row = (await stock.PageAsync(null, new StockQuery(CategoryId: category.Id))).Value!.Items.Single();
        Assert.Equal(mine.Id, row.ProductId);
        Assert.Equal(A.Id, row.ProductStoreId);

        SignIn(Role.Admin);
        Assert.Equal(CatalogAdminStatus.NotFound, (await stock.SetAsync(B.Id, variant, new SetStockRequest(true, 5))).Status);
        Assert.DoesNotContain((await stock.ListAsync(B.Id)).Value!, item => item.ProductId == mine.Id);

        Assert.DoesNotContain((await data.GetActiveProductPageAsync(null, null, 0, 200)).Items, product => product.Id == mine.Id);
        Assert.Contains((await data.GetStoreProductPageAsync(A.Id, null, null, 0, 200)).Items, product => product.Id == mine.Id);
        Assert.DoesNotContain((await data.GetStoreProductPageAsync(B.Id, null, null, 0, 200)).Items, product => product.Id == mine.Id);
    }

    [Fact]
    public async Task A_page_by_product_holds_every_size_of_its_products()
    {
        var category = await OwnCategoryAsync(A);
        var first = await OwnProductAsync(A, category.Id, "OWN-1");
        await OwnProductAsync(A, category.Id, "OWN-2");
        data.Variants.Add(new ProductVariant { ProductId = first.Id, Sku = "OWN-1B", Label = "2 pc", Price = 35, SortOrder = 1, IsActive = true });
        Assert.Equal(CatalogAdminStatus.Succeeded, (await stock.SetAsync(null, first.Variants.Single().Id, new SetStockRequest(true, 5))).Status);

        var page = (await stock.PageAsync(null, new StockQuery(PageSize: 1, CategoryId: category.Id, ByProduct: true))).Value!;
        Assert.Equal(2, page.TotalCount);
        Assert.Equal(2, page.Items.Count);
        Assert.All(page.Items, row => Assert.Equal(first.Id, row.ProductId));

        var sold = (await stock.PageAsync(null, new StockQuery(CarriedOnly: true, CategoryId: category.Id, ByProduct: true))).Value!;
        Assert.Equal(1, sold.TotalCount);
        Assert.Equal(2, sold.Items.Count);
    }

    [Fact]
    public async Task A_product_cannot_go_into_another_stores_category_and_an_administrator_adding_there_adds_to_that_store()
    {
        var category = await OwnCategoryAsync(A);
        Manager(B);
        Assert.Equal(CatalogAdminStatus.Invalid, (await products.CreateAsync(new CreateProductRequest("B-1", "B", "d", category.Id, "1 pc", 5))).Status);

        SignIn(Role.Admin);
        var made = await products.CreateAsync(new CreateProductRequest("AD-1", "Added", "d", category.Id, "1 pc", 5));
        Assert.Equal(A.Id, made.Value!.StoreId);
        var shared = data.Products.First(product => product.StoreId is null);
        Assert.Equal(CatalogAdminStatus.Invalid, (await products.UpdateAsync(shared.Id, new UpdateProductRequest(shared.Name, "d", category.Id, "1 pc", true))).Status);
    }
}
