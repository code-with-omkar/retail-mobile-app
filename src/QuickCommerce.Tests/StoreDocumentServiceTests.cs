using QuickCommerce.Application.DTOs;
using QuickCommerce.Application.Interfaces;
using QuickCommerce.Application.Services;
using QuickCommerce.Application.Validators;
using QuickCommerce.Domain;
using Xunit;
using static QuickCommerce.Tests.Onboarding;

namespace QuickCommerce.Tests;

public sealed class StoreDocumentServiceTests
{
    private sealed class Harness
    {
        public FakeRegistrationStore Store { get; } = new();
        public FakeScopes Scopes { get; } = new();
        public FakePhones Phones { get; } = new();
        public FakeDocumentStorage Storage { get; } = new();
        public StoreOnboardingSettings Settings { get; } = new();
        public StoreDocumentService Documents { get; }
        public StoreRegistrationService Registrations { get; }
        public FakeNotifier Notifier { get; } = new();

        public Harness()
        {
            Phones.Tokens[Token] = Phone;
            Phones.Tokens["other"] = "9123456780";
            var access = new RegistrationAccessResolver(Store, Scopes, Phones, new RegistrationSettings());
            Documents = new StoreDocumentService(access, Store, Storage, Settings, TimeProvider.System);
            Registrations = new StoreRegistrationService(Store, access, new ReversibleProtector(), new StoreRegistrationDraftValidator(), new StoreRegistrationSubmitValidator(), new RegistrationSettings(), Notifier, TimeProvider.System);
        }

        public async Task<StoreRegistration> DraftAsync()
        {
            await Registrations.SaveApplicationAsync(Token, Complete());
            return Store.Items.Single(i => i.OwnerPhone == Phone);
        }

        public Task<StoreRegistrationResult<StoreRegistrationResponse>> Upload(string? token, StoreDocumentType type, byte[] bytes, string? name = "pan.pdf", Guid? registrationId = null) =>
            Documents.UploadAsync(new DocumentAccess(registrationId, token), type, name, new MemoryStream(bytes));
    }

    [Fact]
    public async Task An_applicant_uploads_a_pdf_and_the_missing_list_shrinks()
    {
        var h = new Harness();
        await h.DraftAsync();

        var result = await h.Upload(Token, StoreDocumentType.PanCard, Pdf);

        Assert.True(result.Succeeded, result.Message);
        var document = Assert.Single(result.Value!.Documents);
        Assert.Equal((StoreDocumentType.PanCard, "application/pdf", (long)Pdf.Length, "pan.pdf"), (document.Type, document.ContentType, document.SizeBytes, document.FileName));
        Assert.DoesNotContain(StoreDocumentType.PanCard, result.Value.MissingDocuments);
        Assert.Contains(StoreDocumentType.OwnerIdProof, result.Value.MissingDocuments);
        Assert.Equal(Pdf, h.Storage.Files.Values.Single());
    }

    [Fact]
    public async Task The_type_comes_from_the_file_content_not_the_name_or_the_client()
    {
        var h = new Harness();
        await h.DraftAsync();

        Assert.Equal("image/png", (await h.Upload(Token, StoreDocumentType.OwnerIdProof, Png, "id.pdf")).Value!.Documents.Single().ContentType);
        Assert.Equal("image/jpeg", (await h.Upload(Token, StoreDocumentType.StorePhoto, Jpeg, "x.exe")).Value!.Documents.Single(d => d.Type == StoreDocumentType.StorePhoto).ContentType);

        var script = await h.Upload(Token, StoreDocumentType.PanCard, "<script>alert(1)</script>"u8.ToArray(), "pan.pdf");
        Assert.Equal(StoreRegistrationOutcome.Invalid, script.Outcome);
        var exe = await h.Upload(Token, StoreDocumentType.PanCard, [0x4D, 0x5A, 0x90, 0x00], "pan.jpg");
        Assert.Equal(StoreRegistrationOutcome.Invalid, exe.Outcome);
    }

    [Fact]
    public async Task A_store_photo_must_be_an_image()
    {
        var h = new Harness();
        await h.DraftAsync();
        Assert.Equal(StoreRegistrationOutcome.Invalid, (await h.Upload(Token, StoreDocumentType.StorePhoto, Pdf)).Outcome);
    }

    [Fact]
    public async Task Empty_and_oversized_files_are_refused_and_nothing_is_stored()
    {
        var h = new Harness();
        await h.DraftAsync();

        Assert.Equal(StoreRegistrationOutcome.Invalid, (await h.Upload(Token, StoreDocumentType.PanCard, [])).Outcome);
        var tooBig = Pdf.Concat(new byte[h.Settings.MaxDocumentBytes]).ToArray();
        var result = await h.Upload(Token, StoreDocumentType.PanCard, tooBig);
        Assert.Equal(StoreRegistrationOutcome.Invalid, result.Outcome);
        Assert.Contains("too large", result.Message);
        Assert.Empty(h.Storage.Files);
        Assert.Empty(h.Store.Items.Single().Documents);
    }

    [Fact]
    public async Task Uploading_the_same_type_again_replaces_the_file_and_deletes_the_old_one()
    {
        var h = new Harness();
        await h.DraftAsync();
        await h.Upload(Token, StoreDocumentType.PanCard, Pdf);
        var firstKey = h.Store.Items.Single().Documents.Single().StorageKey;

        var again = await h.Upload(Token, StoreDocumentType.PanCard, Png, "new.png");

        var document = Assert.Single(again.Value!.Documents);
        Assert.Equal(("image/png", "new.png"), (document.ContentType, document.FileName));
        Assert.DoesNotContain(firstKey, h.Storage.Files.Keys);
        Assert.Single(h.Storage.Files);
    }

    [Fact]
    public async Task File_names_are_cleaned_and_never_used_as_paths()
    {
        var h = new Harness();
        await h.DraftAsync();

        var result = await h.Upload(Token, StoreDocumentType.PanCard, Pdf, @"..\..\etc/pass<wd>.pdf");
        Assert.Equal("passwd.pdf", result.Value!.Documents.Single().FileName);
        Assert.All(h.Storage.Files.Keys, key => Assert.Matches("^[0-9a-f]{32}$", key));
        Assert.Equal("document.pdf", StoreDocumentRules.SafeFileName("   ", "application/pdf"));
    }

    [Fact]
    public async Task Removing_a_document_deletes_it_and_the_file()
    {
        var h = new Harness();
        await h.DraftAsync();
        var id = (await h.Upload(Token, StoreDocumentType.PanCard, Pdf)).Value!.Documents.Single().Id;

        var removed = await h.Documents.RemoveAsync(new DocumentAccess(null, Token), id);

        Assert.True(removed.Succeeded);
        Assert.Empty(removed.Value!.Documents);
        Assert.Empty(h.Storage.Files);
        Assert.Equal(StoreRegistrationOutcome.NotFound, (await h.Documents.RemoveAsync(new DocumentAccess(null, Token), id)).Outcome);
    }

    [Fact]
    public async Task A_failed_save_does_not_leave_an_orphaned_file()
    {
        var h = new Harness();
        await h.DraftAsync();
        h.Store.FailSave = true;

        await Assert.ThrowsAsync<InvalidOperationException>(() => h.Upload(Token, StoreDocumentType.PanCard, Pdf));
        Assert.Empty(h.Storage.Files);
    }

    [Fact]
    public async Task Without_a_valid_session_nothing_can_be_uploaded_or_removed()
    {
        var h = new Harness();
        await h.DraftAsync();

        Assert.Equal(StoreRegistrationOutcome.Unauthorized, (await h.Upload("expired", StoreDocumentType.PanCard, Pdf)).Outcome);
        Assert.Equal(StoreRegistrationOutcome.Unauthorized, (await h.Upload(null, StoreDocumentType.PanCard, Pdf)).Outcome);
        Assert.Equal(StoreRegistrationOutcome.Unauthorized, (await h.Documents.RemoveAsync(new DocumentAccess(null, null), Guid.NewGuid())).Outcome);
        Assert.Empty(h.Storage.Files);
    }

    [Fact]
    public async Task An_applicant_can_only_touch_their_own_application()
    {
        var h = new Harness();
        var mine = await h.DraftAsync();
        await h.Upload(Token, StoreDocumentType.PanCard, Pdf);
        var documentId = mine.Documents.Single().Id;

        // Another verified phone has no application: nothing to upload to, nothing of mine to remove.
        Assert.Equal(StoreRegistrationOutcome.NotFound, (await h.Upload("other", StoreDocumentType.PanCard, Pdf)).Outcome);
        Assert.Equal(StoreRegistrationOutcome.NotFound, (await h.Documents.RemoveAsync(new DocumentAccess(null, "other"), documentId)).Outcome);
        Assert.Single(mine.Documents);
    }

    [Fact]
    public async Task Documents_are_locked_once_submitted_and_open_again_when_more_information_is_requested()
    {
        var h = new Harness();
        var registration = await h.DraftAsync();
        AttachRequiredDocuments(registration);
        await h.Registrations.SubmitApplicationAsync(Token);

        Assert.Equal(StoreRegistrationOutcome.Conflict, (await h.Upload(Token, StoreDocumentType.StorePhoto, Jpeg)).Outcome);
        Assert.Equal(StoreRegistrationOutcome.Conflict, (await h.Documents.RemoveAsync(new DocumentAccess(null, Token), registration.Documents.First().Id)).Outcome);

        h.Scopes.Current = Scope(AdminA);
        await h.Registrations.RequestInfoAsync(registration.Id, "Photo needed");
        Assert.True((await h.Upload(Token, StoreDocumentType.StorePhoto, Jpeg)).Succeeded);
    }

    [Fact]
    public async Task An_admin_can_add_documents_on_behalf_but_a_non_admin_cannot()
    {
        var h = new Harness();
        h.Scopes.Current = Scope(AdminA);
        var id = (await h.Registrations.CreateDraftAsync(Complete())).Value!.Id;

        Assert.True((await h.Upload(null, StoreDocumentType.PanCard, Pdf, registrationId: id)).Succeeded);

        h.Scopes.Current = Scope(AdminA, "StoreStaff");
        Assert.Equal(StoreRegistrationOutcome.Unauthorized, (await h.Upload(null, StoreDocumentType.OwnerIdProof, Pdf, registrationId: id)).Outcome);
        h.Scopes.Current = Scope(AdminA, organizationId: Guid.NewGuid());
        Assert.Equal(StoreRegistrationOutcome.NotFound, (await h.Upload(null, StoreDocumentType.OwnerIdProof, Pdf, registrationId: id)).Outcome);
    }

    [Fact]
    public async Task Only_an_admin_in_the_same_organization_can_download_a_file()
    {
        var h = new Harness();
        var registration = await h.DraftAsync();
        await h.Upload(Token, StoreDocumentType.PanCard, Png, "pan.png");
        var documentId = registration.Documents.Single().Id;

        h.Scopes.Current = Scope(AdminA);
        var opened = await h.Documents.OpenAsync(registration.Id, documentId);
        Assert.True(opened.Succeeded);
        Assert.Equal(("image/png", "pan.png"), (opened.Value!.ContentType, opened.Value.FileName));
        Assert.Equal(Png, opened.Value.Content);
        Assert.Equal(StoreRegistrationOutcome.NotFound, (await h.Documents.OpenAsync(registration.Id, Guid.NewGuid())).Outcome);

        h.Scopes.Current = Scope(AdminA, "StoreStaff");
        Assert.Equal(StoreRegistrationOutcome.Unauthorized, (await h.Documents.OpenAsync(registration.Id, documentId)).Outcome);
        h.Scopes.Current = Scope(AdminA, organizationId: Guid.NewGuid());
        Assert.Equal(StoreRegistrationOutcome.NotFound, (await h.Documents.OpenAsync(registration.Id, documentId)).Outcome);
        h.Scopes.Current = null;
        Assert.Equal(StoreRegistrationOutcome.Unauthorized, (await h.Documents.OpenAsync(registration.Id, documentId)).Outcome);
    }

    [Theory]
    [InlineData(new byte[] { 0x25, 0x50, 0x44, 0x46, 0x2D }, "application/pdf")]
    [InlineData(new byte[] { 0xFF, 0xD8, 0xFF }, "image/jpeg")]
    [InlineData(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }, "image/png")]
    [InlineData(new byte[] { 0x47, 0x49, 0x46, 0x38 }, null)]
    [InlineData(new byte[] { 0x25, 0x50, 0x44 }, null)]
    [InlineData(new byte[0], null)]
    public void Content_types_are_recognized_from_the_first_bytes(byte[] bytes, string? expected) =>
        Assert.Equal(expected, StoreDocumentRules.DetectContentType(bytes));
}
