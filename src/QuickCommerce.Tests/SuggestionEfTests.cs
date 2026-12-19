using Microsoft.EntityFrameworkCore;
using QuickCommerce.Application.DTOs;
using QuickCommerce.Application.Interfaces;
using QuickCommerce.Application.Services;
using QuickCommerce.Domain;
using QuickCommerce.Infrastructure.Persistence;
using Xunit;
using static QuickCommerce.Tests.CheckoutEfIntegrationTests;

namespace QuickCommerce.Tests;

/// <summary>The suggestion box against a real SQL Server (opt-in, like the other SQL tests).</summary>
[Collection("SqlServer")]
public sealed class SuggestionEfTests
{
    private sealed class Who(UserContext? context) : ICurrentUserContextResolver
    {
        public Task<UserContext?> ResolveAsync(CancellationToken cancellationToken = default) => Task.FromResult(context);
    }

    private static SuggestionService As(QuickCommerceDbContext db, Guid userId, Guid organizationId, Role role) =>
        new(new EfSuggestionStore(db), new Who(new UserContext(userId, organizationId, null, role)));

    [Fact]
    public async Task A_customer_sends_a_few_a_day_and_only_an_administrator_reads_them()
    {
        if (ConnectionString is null) { return; }
        await using var world = await World.CreateAsync(1, 10);
        await using var db = world.Db();
        var userId = await db.Customers.Where(customer => customer.Id == world.CustomerIds[0]).Select(customer => customer.UserId).SingleAsync();
        var organizationId = await db.Stores.Where(store => store.Id == world.Store.Id).Select(store => store.OrganizationId).SingleAsync();
        try
        {
            var customer = As(db, userId, organizationId, Role.Customer);
            var admin = As(db, Guid.NewGuid(), organizationId, Role.Admin);

            Assert.Equal(SuggestionStatus.Invalid, (await customer.AddAsync("  hi ")).Status);
            Assert.Equal(SuggestionStatus.Invalid, (await customer.AddAsync(new string('a', 1001))).Status);
            for (var i = 0; i < SuggestionService.PerDay; i++)
            {
                Assert.Equal(SuggestionStatus.Succeeded, (await customer.AddAsync($"  Idea number {i}  ")).Status);
            }

            Assert.Equal(SuggestionStatus.TooMany, (await customer.AddAsync("One more idea")).Status);
            Assert.Equal(SuggestionStatus.Forbidden, (await admin.AddAsync("An admin idea")).Status);
            Assert.Equal(SuggestionStatus.Forbidden, (await customer.ListAsync(1, 25)).Status);

            var list = (await admin.ListAsync(1, 2)).Value!;
            Assert.Equal(2, list.Items.Count);
            Assert.True(list.TotalCount >= SuggestionService.PerDay);
            Assert.Equal("Idea number 4", list.Items[0].Text);
            Assert.False(string.IsNullOrEmpty(list.Items[0].CustomerName));
        }
        finally
        {
            await db.Suggestions.Where(item => item.UserId == userId).ExecuteDeleteAsync();
        }
    }
}
