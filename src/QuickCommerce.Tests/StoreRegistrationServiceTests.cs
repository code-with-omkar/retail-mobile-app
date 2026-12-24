using QuickCommerce.Application.DTOs;
using QuickCommerce.Application.Interfaces;
using QuickCommerce.Application.Services;
using QuickCommerce.Application.Validators;
using QuickCommerce.Domain;
using Xunit;
using static QuickCommerce.Tests.Onboarding;

namespace QuickCommerce.Tests;

public sealed class StoreRegistrationServiceTests
{
    private sealed class Harness
    {
        public FakeRegistrationStore Store { get; } = new();
        public FakeScopes Scopes { get; } = new();
        public FakePhones Phones { get; } = new();
        public StoreRegistrationService Service { get; }
        public FakeNotifier Notifier { get; } = new();

        public Harness()
        {
            Phones.Tokens[Token] = Phone;
            var access = new RegistrationAccessResolver(Store, Scopes, Phones, new RegistrationSettings());
            Service = new StoreRegistrationService(Store, access, new ReversibleProtector(), new StoreRegistrationDraftValidator(), new StoreRegistrationSubmitValidator(), new RegistrationSettings(), Notifier, TimeProvider.System);
        }

        /// <summary>The applicant saves a complete application and uploads every required document.</summary>
        public async Task<StoreRegistration> ApplicantReadyAsync(string name = "Sai Kirana")
        {
            var saved = await Service.SaveApplicationAsync(Token, Complete(name));
            Assert.True(saved.Succeeded, saved.Message);
            var registration = Store.Items.Single(i => i.Id == saved.Value!.Id);
            AttachRequiredDocuments(registration);
            return registration;
        }
    }

    // ---------- the applicant ----------

    [Fact]
    public async Task A_verified_phone_starts_a_draft_that_is_locked_to_that_phone()
    {
        var h = new Harness();
        var result = await h.Service.SaveApplicationAsync(Token, Complete() with { OwnerPhone = "9000000000" });

        Assert.True(result.Succeeded, result.Message);
        var saved = Assert.Single(h.Store.Items);
        Assert.Equal((StoreRegistrationStatus.Draft, StoreRegistrationSource.Self, Phone, OrgId), (saved.Status, saved.Source, saved.OwnerPhone, saved.OrganizationId));
        Assert.NotNull(saved.PhoneVerifiedAt);
        Assert.True(result.Value!.PhoneVerified);
        Assert.Matches("^SR-[A-Z2-9]{8}$", saved.ReferenceCode);
    }

    [Fact]
    public async Task Saving_again_updates_the_same_draft_and_loading_returns_it()
    {
        var h = new Harness();
        var first = await h.Service.SaveApplicationAsync(Token, Complete("Old name"));
        var second = await h.Service.SaveApplicationAsync(Token, Complete("New name"));

        Assert.Equal(first.Value!.Id, second.Value!.Id);
        Assert.Single(h.Store.Items);
        Assert.Equal("New name", (await h.Service.GetApplicationAsync(Token)).Value!.StoreName);
    }

    [Fact]
    public async Task Loading_with_no_application_yet_returns_nothing_and_a_bad_token_is_refused()
    {
        var h = new Harness();
        var none = await h.Service.GetApplicationAsync(Token);
        Assert.True(none.Succeeded);
        Assert.Null(none.Value);

        Assert.Equal(StoreRegistrationOutcome.Unauthorized, (await h.Service.GetApplicationAsync("bad")).Outcome);
        Assert.Equal(StoreRegistrationOutcome.Unauthorized, (await h.Service.SaveApplicationAsync(null, Complete())).Outcome);
        Assert.Equal(StoreRegistrationOutcome.Unauthorized, (await h.Service.SubmitApplicationAsync("bad")).Outcome);
        Assert.Empty(h.Store.Items);
    }

    [Fact]
    public async Task Details_are_normalized_and_the_bank_account_is_never_stored_in_clear()
    {
        var h = new Harness();
        await h.Service.SaveApplicationAsync(Token, Complete(account: "1234 5678 9012"));

        var saved = h.Store.Items.Single();
        Assert.Equal(("ABCDE1234F", "27ABCDE1234F1Z5", "HDFC0001234", "asha@example.com"), (saved.Pan, saved.GstNumber, saved.BankIfsc, saved.OwnerEmail));
        Assert.Equal("9012", saved.BankAccountLast4);
        Assert.DoesNotContain("123456789012", saved.BankAccountProtected);
    }

    [Fact]
    public async Task Malformed_details_are_rejected_with_messages_even_in_a_draft()
    {
        var h = new Harness();
        var result = await h.Service.SaveApplicationAsync(Token, Complete() with { Pan = "NOTAPAN", BankIfsc = "123", BankAccountNumber = "12", GstNumber = "123" });

        Assert.Equal(StoreRegistrationOutcome.Invalid, result.Outcome);
        Assert.Contains("PAN must look like ABCDE1234F.", result.Errors!);
        Assert.Contains("IFSC must look like HDFC0001234.", result.Errors!);
        Assert.Contains("Account number must be 9 to 18 digits.", result.Errors!);
        Assert.Empty(h.Store.Items);
    }

    [Fact]
    public async Task Submitting_needs_every_field_and_every_required_document()
    {
        var h = new Harness();
        await h.Service.SaveApplicationAsync(Token, Complete());
        var noDocs = await h.Service.SubmitApplicationAsync(Token);

        Assert.Equal(StoreRegistrationOutcome.Invalid, noDocs.Outcome);
        Assert.Contains("Upload the pan card.", noDocs.Errors!);
        Assert.Contains("Upload the owner id proof.", noDocs.Errors!);
        Assert.Contains("Upload the cancelled cheque or bank proof.", noDocs.Errors!);
        Assert.Contains("Upload the gst certificate.", noDocs.Errors!);
        Assert.Contains("Upload the fssai or shop licence.", noDocs.Errors!);
        Assert.Equal(StoreRegistrationStatus.Draft, h.Store.Items.Single().Status);
    }

    [Fact]
    public async Task GST_and_licence_documents_are_only_required_when_those_numbers_are_given()
    {
        var h = new Harness();
        await h.Service.SaveApplicationAsync(Token, Complete() with { GstNumber = null, LicenseNumber = null });
        var registration = h.Store.Items.Single();

        Assert.Equal([StoreDocumentType.PanCard, StoreDocumentType.OwnerIdProof, StoreDocumentType.CancelledCheque], StoreDocumentRules.Required(registration));
        AttachRequiredDocuments(registration);
        var submitted = await h.Service.SubmitApplicationAsync(Token);
        Assert.True(submitted.Succeeded, string.Join("; ", submitted.Errors ?? []));
    }

    [Fact]
    public async Task A_complete_application_submits_and_is_then_locked()
    {
        var h = new Harness();
        await h.ApplicantReadyAsync();

        var submitted = await h.Service.SubmitApplicationAsync(Token);
        Assert.True(submitted.Succeeded, string.Join("; ", submitted.Errors ?? []));
        Assert.Equal(StoreRegistrationStatus.Submitted, submitted.Value!.Status);
        Assert.Empty(submitted.Value.MissingDocuments);

        Assert.Equal(StoreRegistrationOutcome.Conflict, (await h.Service.SaveApplicationAsync(Token, Complete("Changed"))).Outcome);
        Assert.Equal(StoreRegistrationOutcome.Conflict, (await h.Service.SubmitApplicationAsync(Token)).Outcome);
    }

    [Fact]
    public async Task After_a_rejection_the_same_phone_can_start_a_new_application()
    {
        var h = new Harness();
        var first = await h.ApplicantReadyAsync();
        await h.Service.SubmitApplicationAsync(Token);
        h.Scopes.Current = Scope(AdminA);
        await h.Service.RejectAsync(first.Id, "Licence expired");

        var again = await h.Service.SaveApplicationAsync(Token, Complete("Second try"));

        Assert.True(again.Succeeded, again.Message);
        Assert.NotEqual(first.Id, again.Value!.Id);
        Assert.Equal(2, h.Store.Items.Count);
    }

    [Fact]
    public async Task An_approved_phone_cannot_register_a_second_store()
    {
        var h = new Harness();
        var registration = await h.ApplicantReadyAsync();
        await h.Service.SubmitApplicationAsync(Token);
        h.Scopes.Current = Scope(AdminA);
        Assert.True((await h.Service.ApproveAsync(registration.Id)).Succeeded);

        Assert.Equal(StoreRegistrationOutcome.Conflict, (await h.Service.SaveApplicationAsync(Token, Complete("Another"))).Outcome);
    }

    [Fact]
    public async Task Saving_fails_cleanly_when_no_organization_can_be_chosen()
    {
        var h = new Harness();
        h.Store.OrganizationId = null;
        Assert.Equal(StoreRegistrationOutcome.Invalid, (await h.Service.SaveApplicationAsync(Token, Complete())).Outcome);
    }

    [Fact]
    public async Task Status_needs_the_reference_and_the_owner_phone_and_never_reveals_which_was_wrong()
    {
        var h = new Harness();
        var registration = await h.ApplicantReadyAsync();
        await h.Service.SubmitApplicationAsync(Token);

        var ok = await h.Service.GetPublicStatusAsync(new(registration.ReferenceCode.ToLowerInvariant(), "98765-43210"));
        Assert.True(ok.Succeeded);
        Assert.Equal(StoreRegistrationStatus.Submitted, ok.Value!.Status);

        var wrongPhone = await h.Service.GetPublicStatusAsync(new(registration.ReferenceCode, "9999999999"));
        var unknownReference = await h.Service.GetPublicStatusAsync(new("SR-ZZZZZZZZ", Phone));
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
        Assert.Equal(StoreRegistrationOutcome.Unauthorized, (await h.Service.SubmitAsync(Guid.NewGuid())).Outcome);
    }

    [Fact]
    public async Task An_admin_can_save_an_incomplete_draft_then_finish_and_submit_it()
    {
        var h = new Harness();
        h.Scopes.Current = Scope(AdminA);

        var draft = await h.Service.CreateDraftAsync(new StoreRegistrationRequest("Sai Kirana", null, null, null, null, null, null, null, null, null, null, null, null, null, null));
        Assert.True(draft.Succeeded, draft.Message);
        Assert.Equal((StoreRegistrationStatus.Draft, StoreRegistrationSource.Admin, AdminA, false), (draft.Value!.Status, draft.Value.Source, draft.Value.RegisteredByUserId, draft.Value.PhoneVerified));
        Assert.Equal(StoreRegistrationOutcome.Invalid, (await h.Service.SubmitAsync(draft.Value.Id)).Outcome);

        Assert.True((await h.Service.UpdateAsync(draft.Value.Id, Complete())).Succeeded);
        var withoutDocs = await h.Service.SubmitAsync(draft.Value.Id);
        Assert.Equal(StoreRegistrationOutcome.Invalid, withoutDocs.Outcome);

        AttachRequiredDocuments(h.Store.Items.Single());
        var submitted = await h.Service.SubmitAsync(draft.Value.Id);
        Assert.True(submitted.Succeeded, string.Join("; ", submitted.Errors ?? []));
        Assert.Equal("9012", submitted.Value!.BankAccountLast4);
    }

    [Fact]
    public async Task Editing_without_retyping_the_account_number_keeps_the_stored_one()
    {
        var h = new Harness();
        h.Scopes.Current = Scope(AdminA);
        var id = (await h.Service.CreateDraftAsync(Complete())).Value!.Id;
        AttachRequiredDocuments(h.Store.Items.Single());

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
        AttachRequiredDocuments(h.Store.Items.Single());
        await h.Service.SubmitAsync(id);

        Assert.Equal(StoreRegistrationOutcome.Conflict, (await h.Service.UpdateAsync(id, Complete())).Outcome);
        Assert.Equal(StoreRegistrationOutcome.Conflict, (await h.Service.SubmitAsync(id)).Outcome);
    }

    [Fact]
    public async Task Another_organizations_registrations_are_invisible()
    {
        var h = new Harness();
        var registration = await h.ApplicantReadyAsync();
        h.Scopes.Current = Scope(AdminA, organizationId: Guid.NewGuid());

        Assert.Equal(StoreRegistrationOutcome.NotFound, (await h.Service.GetAsync(registration.Id)).Outcome);
        Assert.Equal(StoreRegistrationOutcome.NotFound, (await h.Service.ApproveAsync(registration.Id)).Outcome);
        Assert.Equal(StoreRegistrationOutcome.NotFound, (await h.Service.SubmitAsync(registration.Id)).Outcome);
        Assert.Empty((await h.Service.ListAsync(null)).Value!);
    }

    // ---------- review ----------

    [Fact]
    public async Task Approving_creates_the_store_and_links_it()
    {
        var h = new Harness();
        var registration = await h.ApplicantReadyAsync();
        await h.Service.SubmitApplicationAsync(Token);
        h.Scopes.Current = Scope(AdminA);

        var result = await h.Service.ApproveAsync(registration.Id);

        Assert.True(result.Succeeded, result.Message);
        var created = Assert.Single(h.Store.Stores);
        Assert.Equal(("Sai Kirana", "12 Market Road, Pune", 5d, "0202555 0100".Replace(" ", ""), OrgId), (created.Name, created.Address, created.ServiceRadiusKm, created.PhoneNumber, created.OrganizationId));
        Assert.Equal((StoreRegistrationStatus.Approved, created.Id, AdminA), (result.Value!.Status, result.Value.StoreId, registration.ReviewedByUserId));
        Assert.Equal(StoreRegistrationOutcome.Conflict, (await h.Service.ApproveAsync(registration.Id)).Outcome);
    }

    [Fact]
    public async Task Approval_is_blocked_if_a_required_document_has_gone_missing()
    {
        var h = new Harness();
        var registration = await h.ApplicantReadyAsync();
        await h.Service.SubmitApplicationAsync(Token);
        registration.Documents.RemoveAll(d => d.Type == StoreDocumentType.PanCard);
        h.Scopes.Current = Scope(AdminA);

        Assert.Equal(StoreRegistrationOutcome.Conflict, (await h.Service.ApproveAsync(registration.Id)).Outcome);
        Assert.Empty(h.Store.Stores);
    }

    [Fact]
    public async Task The_store_phone_falls_back_to_the_owner_phone()
    {
        var h = new Harness();
        await h.Service.SaveApplicationAsync(Token, Complete() with { StorePhone = null });
        var registration = h.Store.Items.Single();
        AttachRequiredDocuments(registration);
        await h.Service.SubmitApplicationAsync(Token);
        h.Scopes.Current = Scope(AdminA);

        await h.Service.ApproveAsync(registration.Id);
        Assert.Equal(Phone, h.Store.Stores.Single().PhoneNumber);
    }

    [Fact]
    public async Task The_admin_who_entered_an_application_cannot_approve_it_but_another_can()
    {
        var h = new Harness();
        h.Scopes.Current = Scope(AdminA);
        var id = (await h.Service.CreateDraftAsync(Complete())).Value!.Id;
        AttachRequiredDocuments(h.Store.Items.Single());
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
        var registration = await h.ApplicantReadyAsync();
        await h.Service.SubmitApplicationAsync(Token);
        h.Scopes.Current = Scope(AdminA);

        Assert.Equal(StoreRegistrationOutcome.Conflict, (await h.Service.ApproveAsync(registration.Id)).Outcome);
        Assert.Equal(StoreRegistrationStatus.Submitted, registration.Status);
    }

    [Fact]
    public async Task Losing_the_name_race_at_save_time_is_a_conflict_not_an_error()
    {
        var h = new Harness();
        var registration = await h.ApplicantReadyAsync();
        await h.Service.SubmitApplicationAsync(Token);
        h.Store.FailApprovalSave = true;
        h.Scopes.Current = Scope(AdminA);

        Assert.Equal(StoreRegistrationOutcome.Conflict, (await h.Service.ApproveAsync(registration.Id)).Outcome);
    }

    [Fact]
    public async Task Asking_for_information_lets_the_owner_see_it_and_fix_it_then_resubmit()
    {
        var h = new Harness();
        var registration = await h.ApplicantReadyAsync();
        await h.Service.SubmitApplicationAsync(Token);
        h.Scopes.Current = Scope(AdminA);

        Assert.Equal(StoreRegistrationOutcome.Invalid, (await h.Service.RequestInfoAsync(registration.Id, "  ")).Outcome);
        Assert.Equal(StoreRegistrationOutcome.Invalid, (await h.Service.RejectAsync(registration.Id, "")).Outcome);

        var asked = await h.Service.RequestInfoAsync(registration.Id, "PAN photo is unclear");
        Assert.Equal(StoreRegistrationStatus.NeedsInfo, asked.Value!.Status);
        var status = await h.Service.GetPublicStatusAsync(new(registration.ReferenceCode, Phone));
        Assert.Equal(("PAN photo is unclear", StoreRegistrationStatus.NeedsInfo), (status.Value!.ReviewNote, status.Value.Status));

        // The owner corrects it herself and sends it back.
        Assert.True((await h.Service.SaveApplicationAsync(Token, Complete() with { Pan = "ZZZZZ9999Z" })).Succeeded);
        Assert.True((await h.Service.SubmitApplicationAsync(Token)).Succeeded);
        Assert.Null(registration.ReviewNote);

        var rejected = await h.Service.RejectAsync(registration.Id, "Licence expired");
        Assert.Equal((StoreRegistrationStatus.Rejected, "Licence expired"), (rejected.Value!.Status, rejected.Value.ReviewNote));
        Assert.Equal(StoreRegistrationOutcome.Conflict, (await h.Service.ApproveAsync(registration.Id)).Outcome);
    }

    [Fact]
    public async Task Each_decision_notifies_the_owner_once_and_failed_decisions_notify_nobody()
    {
        var h = new Harness();
        var registration = await h.ApplicantReadyAsync();
        await h.Service.SubmitApplicationAsync(Token);
        h.Scopes.Current = Scope(AdminA);
        Assert.Empty(h.Notifier.Notices);

        await h.Service.RequestInfoAsync(registration.Id, "  "); // refused: no note
        await h.Service.RequestInfoAsync(registration.Id, "PAN photo is unclear");
        await h.Service.RequestInfoAsync(registration.Id, "again"); // refused: no longer submitted
        Assert.Equal([(registration.ReferenceCode, StoreRegistrationStatus.NeedsInfo)], h.Notifier.Notices);

        await h.Service.SubmitApplicationAsync(Token);
        await h.Service.ApproveAsync(registration.Id);
        await h.Service.ApproveAsync(registration.Id); // refused: already approved
        Assert.Equal(StoreRegistrationStatus.Approved, h.Notifier.Notices[^1].Status);
        Assert.Equal(2, h.Notifier.Notices.Count);
    }

    [Fact]
    public async Task Listing_filters_by_status_and_shows_documents()
    {
        var h = new Harness();
        var one = await h.ApplicantReadyAsync("One");
        await h.Service.SubmitApplicationAsync(Token);
        h.Scopes.Current = Scope(AdminA);
        await h.Service.CreateDraftAsync(Complete("Two"));

        Assert.Equal(2, (await h.Service.ListAsync(null)).Value!.Count);
        var submitted = Assert.Single((await h.Service.ListAsync(StoreRegistrationStatus.Submitted)).Value!);
        Assert.Equal(("One", StoreDocumentRules.Required(one).Count), (submitted.StoreName, submitted.Documents.Count));
    }
}
