using QuickCommerce.Application.DTOs;
using QuickCommerce.Application.Interfaces;
using QuickCommerce.Application.Services;
using QuickCommerce.Application.Validators;
using QuickCommerce.Domain;
using Xunit;

namespace QuickCommerce.Tests;

public sealed class StoreRegistrationServiceTests
{
    private static readonly Guid OrgId = Guid.Parse("00000000-0000-0000-0000-0000000000a1");
    private static readonly Guid AdminA = Guid.Parse("00000000-0000-0000-0000-00000000aa01");
    private static readonly Guid AdminB = Guid.Parse("00000000-0000-0000-0000-00000000aa02");

    private sealed class Harness
    {
        public FakeStore Store { get; } = new();
        public FakeScopes Scopes { get; } = new();
        public StoreRegistrationService Service { get; }

        public Harness(Guid? organizationId = null)
        {
            Store.OrganizationId = organizationId ?? OrgId;
            Service = new StoreRegistrationService(Store, Scopes, new ReversibleProtector(), new StoreRegistrationDraftValidator(), new StoreRegistrationSubmitValidator(), new RegistrationSettings(), TimeProvider.System);
        }
    }

    private static StoreRegistrationRequest Complete(string name = "Sai Kirana", string? account = "123456789012") => new(
        name, "12 Market Road, Pune", 18.5204, 73.8567, 5, "020 2555 0100", "Asha Patil", "98765 43210", "Asha@Example.com",
        "abcde1234f", "27abcde1234f1z5", "FSSAI-1", "Asha Patil", account, "hdfc0001234");

    // ---------- public application ----------

    [Fact]
    public async Task A_store_can_apply_for_itself_and_gets_a_reference()
    {
        var h = new Harness();
        var result = await h.Service.SubmitPublicAsync(Complete());

        Assert.True(result.Succeeded, result.Message);
        Assert.Matches("^SR-[A-Z2-9]{8}$", result.Value!.ReferenceCode);
        var saved = Assert.Single(h.Store.Items);
        Assert.Equal((StoreRegistrationStatus.Submitted, StoreRegistrationSource.Self, OrgId), (saved.Status, saved.Source, saved.OrganizationId));
        Assert.Null(saved.RegisteredByUserId);
    }

    [Fact]
    public async Task Details_are_normalized_and_the_bank_account_is_never_stored_in_clear()
    {
        var h = new Harness();
        await h.Service.SubmitPublicAsync(Complete(account: "1234 5678 9012"));

        var saved = h.Store.Items.Single();
        Assert.Equal(("ABCDE1234F", "27ABCDE1234F1Z5", "HDFC0001234", "asha@example.com", "9876543210"), (saved.Pan, saved.GstNumber, saved.BankIfsc, saved.OwnerEmail, saved.OwnerPhone));
        Assert.Equal("9012", saved.BankAccountLast4);
        Assert.DoesNotContain("123456789012", saved.BankAccountProtected);
    }

    [Fact]
    public async Task An_incomplete_or_malformed_application_is_rejected_with_messages()
    {
        var h = new Harness();
        var bad = Complete() with { Pan = "NOTAPAN", BankIfsc = "123", StoreName = " ", Latitude = null, BankAccountNumber = "12" };
        var result = await h.Service.SubmitPublicAsync(bad);

        Assert.Equal(StoreRegistrationOutcome.Invalid, result.Outcome);
        Assert.Contains("PAN must look like ABCDE1234F.", result.Errors!);
        Assert.Contains("IFSC must look like HDFC0001234.", result.Errors!);
        Assert.Contains("Store name is required.", result.Errors!);
        Assert.Contains("Pick the store location on the map.", result.Errors!);
        Assert.Contains("Account number must be 9 to 18 digits.", result.Errors!);
        Assert.Empty(h.Store.Items);
    }

    [Fact]
    public async Task Gst_is_optional_but_checked_when_given()
    {
        var h = new Harness();
        Assert.True((await h.Service.SubmitPublicAsync(Complete("A") with { GstNumber = null, LicenseNumber = null })).Succeeded);
        Assert.Equal(StoreRegistrationOutcome.Invalid, (await h.Service.SubmitPublicAsync(Complete("B") with { GstNumber = "123" })).Outcome);
    }

    [Fact]
    public async Task Applying_fails_cleanly_when_no_organization_can_be_chosen()
    {
        var h = new Harness { };
        h.Store.OrganizationId = null;
        var result = await h.Service.SubmitPublicAsync(Complete());
        Assert.Equal(StoreRegistrationOutcome.Invalid, result.Outcome);
    }

    [Fact]
    public async Task Status_needs_the_reference_and_the_owner_phone_and_never_reveals_which_was_wrong()
    {
        var h = new Harness();
        var reference = (await h.Service.SubmitPublicAsync(Complete())).Value!.ReferenceCode;

        var ok = await h.Service.GetPublicStatusAsync(new(reference.ToLowerInvariant(), "98765-43210"));
        Assert.True(ok.Succeeded);
        Assert.Equal(StoreRegistrationStatus.Submitted, ok.Value!.Status);

        var wrongPhone = await h.Service.GetPublicStatusAsync(new(reference, "9999999999"));
        var unknownReference = await h.Service.GetPublicStatusAsync(new("SR-ZZZZZZZZ", "9876543210"));
        Assert.Equal((StoreRegistrationOutcome.NotFound, StoreRegistrationOutcome.NotFound), (wrongPhone.Outcome, unknownReference.Outcome));
        Assert.Equal(wrongPhone.Message, unknownReference.Message);
    }

    // ---------- admin on behalf ----------

    [Fact]
    public async Task Only_an_administrator_can_work_on_registrations()
    {
        var h = new Harness();
        h.Scopes.Current = null;
        Assert.Equal(StoreRegistrationOutcome.Unauthorized, (await h.Service.CreateDraftAsync(Complete())).Outcome);
        h.Scopes.Current = Scope(AdminA, "StoreStaff");
        Assert.Equal(StoreRegistrationOutcome.Unauthorized, (await h.Service.ListAsync(null)).Outcome);
        Assert.Equal(StoreRegistrationOutcome.Unauthorized, (await h.Service.ApproveAsync(Guid.NewGuid())).Outcome);
    }

    [Fact]
    public async Task An_admin_can_save_an_incomplete_draft_then_finish_and_submit_it()
    {
        var h = new Harness();
        h.Scopes.Current = Scope(AdminA);

        var draft = await h.Service.CreateDraftAsync(new StoreRegistrationRequest("Sai Kirana", null, null, null, null, null, null, null, null, null, null, null, null, null, null));
        Assert.True(draft.Succeeded, draft.Message);
        Assert.Equal((StoreRegistrationStatus.Draft, StoreRegistrationSource.Admin, AdminA), (draft.Value!.Status, draft.Value.Source, draft.Value.RegisteredByUserId));

        var early = await h.Service.SubmitAsync(draft.Value.Id);
        Assert.Equal(StoreRegistrationOutcome.Invalid, early.Outcome);

        var updated = await h.Service.UpdateAsync(draft.Value.Id, Complete());
        Assert.True(updated.Succeeded, updated.Message);
        var submitted = await h.Service.SubmitAsync(draft.Value.Id);
        Assert.True(submitted.Succeeded, string.Join("; ", submitted.Errors ?? []));
        Assert.Equal(StoreRegistrationStatus.Submitted, submitted.Value!.Status);
        Assert.Equal("9012", submitted.Value.BankAccountLast4);
    }

    [Fact]
    public async Task Editing_without_retyping_the_account_number_keeps_the_stored_one()
    {
        var h = new Harness();
        h.Scopes.Current = Scope(AdminA);
        var id = (await h.Service.CreateDraftAsync(Complete())).Value!.Id;

        await h.Service.UpdateAsync(id, Complete() with { OwnerName = "Asha P.", BankAccountNumber = null });
        var submitted = await h.Service.SubmitAsync(id);
        Assert.True(submitted.Succeeded, string.Join("; ", submitted.Errors ?? []));
        Assert.Equal("9012", submitted.Value!.BankAccountLast4);
    }

    [Fact]
    public async Task A_submitted_application_cannot_be_edited_or_submitted_again()
    {
        var h = new Harness();
        h.Scopes.Current = Scope(AdminA);
        var id = (await h.Service.CreateDraftAsync(Complete())).Value!.Id;
        await h.Service.SubmitAsync(id);

        Assert.Equal(StoreRegistrationOutcome.Conflict, (await h.Service.UpdateAsync(id, Complete())).Outcome);
        Assert.Equal(StoreRegistrationOutcome.Conflict, (await h.Service.SubmitAsync(id)).Outcome);
    }

    [Fact]
    public async Task Another_organizations_registrations_are_invisible()
    {
        var h = new Harness();
        var reference = (await h.Service.SubmitPublicAsync(Complete())).Value!.ReferenceCode;
        var id = h.Store.Items.Single().Id;
        h.Scopes.Current = Scope(AdminA, organizationId: Guid.NewGuid());

        Assert.Equal(StoreRegistrationOutcome.NotFound, (await h.Service.GetAsync(id)).Outcome);
        Assert.Equal(StoreRegistrationOutcome.NotFound, (await h.Service.ApproveAsync(id)).Outcome);
        Assert.Empty((await h.Service.ListAsync(null)).Value!);
        Assert.NotEmpty(reference);
    }

    // ---------- review ----------

    [Fact]
    public async Task Approving_creates_the_store_and_links_it()
    {
        var h = new Harness();
        await h.Service.SubmitPublicAsync(Complete());
        var id = h.Store.Items.Single().Id;
        h.Scopes.Current = Scope(AdminA);

        var result = await h.Service.ApproveAsync(id);

        Assert.True(result.Succeeded, result.Message);
        var created = Assert.Single(h.Store.Stores);
        Assert.Equal(("Sai Kirana", "12 Market Road, Pune", 5d, "0202555 0100".Replace(" ", ""), OrgId), (created.Name, created.Address, created.ServiceRadiusKm, created.PhoneNumber, created.OrganizationId));
        Assert.Equal((StoreRegistrationStatus.Approved, created.Id, AdminA), (result.Value!.Status, result.Value.StoreId, h.Store.Items.Single().ReviewedByUserId));
        Assert.Equal(StoreRegistrationOutcome.Conflict, (await h.Service.ApproveAsync(id)).Outcome);
    }

    [Fact]
    public async Task The_store_phone_falls_back_to_the_owner_phone()
    {
        var h = new Harness();
        await h.Service.SubmitPublicAsync(Complete() with { StorePhone = null });
        h.Scopes.Current = Scope(AdminA);
        await h.Service.ApproveAsync(h.Store.Items.Single().Id);
        Assert.Equal("9876543210", h.Store.Stores.Single().PhoneNumber);
    }

    [Fact]
    public async Task The_admin_who_entered_an_application_cannot_approve_it_but_another_can()
    {
        var h = new Harness();
        h.Scopes.Current = Scope(AdminA);
        var id = (await h.Service.CreateDraftAsync(Complete())).Value!.Id;
        await h.Service.SubmitAsync(id);

        Assert.Equal(StoreRegistrationOutcome.Unauthorized, (await h.Service.ApproveAsync(id)).Outcome);
        Assert.Empty(h.Store.Stores);

        h.Scopes.Current = Scope(AdminB);
        Assert.True((await h.Service.ApproveAsync(id)).Succeeded);
    }

    [Fact]
    public async Task A_duplicate_store_name_blocks_approval()
    {
        var h = new Harness();
        h.Store.Stores.Add(new Store { OrganizationId = OrgId, Name = "Sai Kirana", Address = "x" });
        await h.Service.SubmitPublicAsync(Complete());
        h.Scopes.Current = Scope(AdminA);

        Assert.Equal(StoreRegistrationOutcome.Conflict, (await h.Service.ApproveAsync(h.Store.Items.Single().Id)).Outcome);
        Assert.Equal(StoreRegistrationStatus.Submitted, h.Store.Items.Single().Status);
    }

    [Fact]
    public async Task Losing_the_name_race_at_save_time_is_a_conflict_not_an_error()
    {
        var h = new Harness { };
        h.Store.FailApprovalSave = true;
        await h.Service.SubmitPublicAsync(Complete());
        h.Scopes.Current = Scope(AdminA);

        Assert.Equal(StoreRegistrationOutcome.Conflict, (await h.Service.ApproveAsync(h.Store.Items.Single().Id)).Outcome);
    }

    [Fact]
    public async Task Asking_for_information_and_rejecting_need_a_note_and_the_owner_can_see_it()
    {
        var h = new Harness();
        var reference = (await h.Service.SubmitPublicAsync(Complete())).Value!.ReferenceCode;
        var id = h.Store.Items.Single().Id;
        h.Scopes.Current = Scope(AdminA);

        Assert.Equal(StoreRegistrationOutcome.Invalid, (await h.Service.RequestInfoAsync(id, "  ")).Outcome);
        Assert.Equal(StoreRegistrationOutcome.Invalid, (await h.Service.RejectAsync(id, "")).Outcome);

        var asked = await h.Service.RequestInfoAsync(id, "PAN photo is unclear");
        Assert.Equal(StoreRegistrationStatus.NeedsInfo, asked.Value!.Status);
        var status = await h.Service.GetPublicStatusAsync(new(reference, "9876543210"));
        Assert.Equal(("PAN photo is unclear", StoreRegistrationStatus.NeedsInfo), (status.Value!.ReviewNote, status.Value.Status));

        // The admin fixes it on the store's behalf and resubmits.
        Assert.True((await h.Service.UpdateAsync(id, Complete() with { Pan = "ZZZZZ9999Z" })).Succeeded);
        Assert.True((await h.Service.SubmitAsync(id)).Succeeded);
        Assert.Null(h.Store.Items.Single().ReviewNote);

        var rejected = await h.Service.RejectAsync(id, "Licence expired");
        Assert.Equal((StoreRegistrationStatus.Rejected, "Licence expired"), (rejected.Value!.Status, rejected.Value.ReviewNote));
        Assert.Equal(StoreRegistrationOutcome.Conflict, (await h.Service.ApproveAsync(id)).Outcome);
    }

    [Fact]
    public async Task Listing_filters_by_status()
    {
        var h = new Harness();
        await h.Service.SubmitPublicAsync(Complete("One"));
        h.Scopes.Current = Scope(AdminA);
        await h.Service.CreateDraftAsync(Complete("Two"));

        Assert.Equal(2, (await h.Service.ListAsync(null)).Value!.Count);
        Assert.Equal("One", Assert.Single((await h.Service.ListAsync(StoreRegistrationStatus.Submitted)).Value!).StoreName);
    }

    // ---------- fakes ----------

    private static AuthorizationScope Scope(Guid userId, string role = "ApplicationAdmin", Guid? organizationId = null) =>
        new(userId, organizationId ?? OrgId, new HashSet<string> { role }, new HashSet<Guid>(), new HashSet<string>());

    private sealed class FakeScopes : IAuthorizationScopeService
    {
        public AuthorizationScope? Current { get; set; }
        public Task<AuthorizationScope?> ResolveAsync(CancellationToken cancellationToken = default) => Task.FromResult(Current);
        public Task<bool> HasPermissionAsync(string permissionCode, CancellationToken cancellationToken = default) => Task.FromResult(false);
        public Task<bool> CanAccessStoreAsync(Guid storeId, CancellationToken cancellationToken = default) => Task.FromResult(false);
        public Task<bool> OwnsCustomerAsync(Guid customerId, CancellationToken cancellationToken = default) => Task.FromResult(false);
        public Task<AuthorizationScope?> ResolveForUserAsync(Guid userId, CancellationToken cancellationToken = default) => Task.FromResult(Current);
    }

    private sealed class ReversibleProtector : ISensitiveDataProtector
    {
        public string Protect(string value) => "enc:" + new string(value.Reverse().ToArray());
        public string Unprotect(string protectedValue) => new(protectedValue["enc:".Length..].Reverse().ToArray());
    }

    private sealed class FakeStore : IStoreRegistrationStore
    {
        public Guid? OrganizationId { get; set; }
        public bool FailApprovalSave { get; set; }
        public List<StoreRegistration> Items { get; } = [];
        public List<Store> Stores { get; } = [];

        public Task<Guid?> ResolveOrganizationAsync(Guid? configuredOrganizationId, CancellationToken cancellationToken = default) => Task.FromResult(OrganizationId);
        public Task<bool> ReferenceExistsAsync(string referenceCode, CancellationToken cancellationToken = default) => Task.FromResult(Items.Any(i => i.ReferenceCode == referenceCode));
        public Task AddAsync(StoreRegistration registration, CancellationToken cancellationToken = default) { Items.Add(registration); return Task.CompletedTask; }
        public Task<StoreRegistration?> GetAsync(Guid id, CancellationToken cancellationToken = default) => Task.FromResult(Items.SingleOrDefault(i => i.Id == id));
        public Task<StoreRegistration?> FindByReferenceAsync(string referenceCode, CancellationToken cancellationToken = default) => Task.FromResult(Items.SingleOrDefault(i => i.ReferenceCode == referenceCode));
        public Task<IReadOnlyList<StoreRegistration>> ListAsync(Guid organizationId, StoreRegistrationStatus? status, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<StoreRegistration>>(Items.Where(i => i.OrganizationId == organizationId && (status is null || i.Status == status)).ToList());
        public Task<bool> StoreNameExistsAsync(Guid organizationId, string name, CancellationToken cancellationToken = default) => Task.FromResult(Stores.Any(s => s.OrganizationId == organizationId && s.Name == name));
        public Task SaveAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task<bool> TryApproveAsync(StoreRegistration registration, Store store, CancellationToken cancellationToken = default)
        {
            if (FailApprovalSave) return Task.FromResult(false);
            Stores.Add(store);
            return Task.FromResult(true);
        }
    }
}
