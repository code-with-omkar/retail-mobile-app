using System.Security.Cryptography;
using QuickCommerce.Application.DTOs;
using QuickCommerce.Application.Interfaces;
using QuickCommerce.Domain;

namespace QuickCommerce.Application.Services;

/// <summary>
/// Supporting files for a store application. Only PDF, JPEG and PNG are accepted, recognized from their content and capped in
/// size. Applicants can add and remove files while the application is a draft or waiting for information; only administrators
/// can read them back. A second upload of the same type replaces the first.
/// </summary>
public sealed class StoreDocumentService(
    RegistrationAccessResolver access,
    IStoreRegistrationStore store,
    IDocumentStorage storage,
    StoreOnboardingSettings settings,
    TimeProvider clock) : IStoreDocumentService
{
    public async Task<StoreRegistrationResult<StoreRegistrationResponse>> UploadAsync(DocumentAccess who, StoreDocumentType type, string? fileName, Stream content, CancellationToken cancellationToken = default)
    {
        var granted = await ResolveEditableAsync(who, cancellationToken);
        if (granted.Failure is not null) return granted.Failure;
        var registration = granted.Access!.Registration!;

        if (!Enum.IsDefined(type)) return new(StoreRegistrationOutcome.Invalid, Message: "Unknown document type.");
        var bytes = await ReadLimitedAsync(content, settings.MaxDocumentBytes, cancellationToken);
        if (bytes is null) return new(StoreRegistrationOutcome.Invalid, Message: $"The file is too large. The limit is {settings.MaxDocumentBytes / (1024 * 1024)} MB.");
        if (bytes.Length == 0) return new(StoreRegistrationOutcome.Invalid, Message: "The file is empty.");

        var contentType = StoreDocumentRules.DetectContentType(bytes);
        if (contentType is null || (type == StoreDocumentType.StorePhoto && contentType == "application/pdf"))
        {
            return new(StoreRegistrationOutcome.Invalid, Message: type == StoreDocumentType.StorePhoto ? "Upload the store photo as a JPG or PNG image." : "Upload a PDF, JPG or PNG file.");
        }

        var newKey = Guid.NewGuid().ToString("N");
        await storage.SaveAsync(newKey, bytes, cancellationToken);

        string? oldKey = null;
        var existing = registration.Documents.FirstOrDefault(document => document.Type == type);
        var safeName = StoreDocumentRules.SafeFileName(fileName, contentType);
        var sha = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
        if (existing is null)
        {
            store.AddDocument(registration, new StoreRegistrationDocument
            {
                RegistrationId = registration.Id, Type = type, FileName = safeName, ContentType = contentType, SizeBytes = bytes.Length,
                StorageKey = newKey, Sha256 = sha, UploadedAt = clock.GetUtcNow().UtcDateTime, UploadedBy = granted.Access.Actor
            });
        }
        else
        {
            oldKey = existing.StorageKey;
            existing.FileName = safeName;
            existing.ContentType = contentType;
            existing.SizeBytes = bytes.Length;
            existing.StorageKey = newKey;
            existing.Sha256 = sha;
            existing.UploadedAt = clock.GetUtcNow().UtcDateTime;
            existing.UploadedBy = granted.Access.Actor;
        }

        try
        {
            await store.SaveAsync(cancellationToken);
        }
        catch
        {
            await storage.DeleteAsync(newKey, CancellationToken.None); // do not leave an orphaned file behind
            throw;
        }

        if (oldKey is not null) await storage.DeleteAsync(oldKey, cancellationToken);
        return new(StoreRegistrationOutcome.Succeeded, StoreRegistrationService.Map(registration));
    }

    public async Task<StoreRegistrationResult<StoreRegistrationResponse>> RemoveAsync(DocumentAccess who, Guid documentId, CancellationToken cancellationToken = default)
    {
        var granted = await ResolveEditableAsync(who, cancellationToken);
        if (granted.Failure is not null) return granted.Failure;
        var registration = granted.Access!.Registration!;
        var document = registration.Documents.FirstOrDefault(item => item.Id == documentId);
        if (document is null) return new(StoreRegistrationOutcome.NotFound, Message: "We could not find that document.");

        store.RemoveDocument(registration, document);
        await store.SaveAsync(cancellationToken);
        await storage.DeleteAsync(document.StorageKey, cancellationToken);
        return new(StoreRegistrationOutcome.Succeeded, StoreRegistrationService.Map(registration));
    }

    public async Task<StoreRegistrationResult<DocumentContent>> OpenAsync(Guid registrationId, Guid documentId, CancellationToken cancellationToken = default)
    {
        var granted = await access.ForAdminAsync(registrationId, cancellationToken);
        if (!granted.Allowed) return new(granted.Failure, Message: granted.Message);
        var document = granted.Registration!.Documents.FirstOrDefault(item => item.Id == documentId);
        var bytes = document is null ? null : await storage.ReadAsync(document.StorageKey, cancellationToken);
        return document is null || bytes is null
            ? new(StoreRegistrationOutcome.NotFound, Message: "We could not find that document.")
            : new(StoreRegistrationOutcome.Succeeded, new DocumentContent(bytes, document.ContentType, document.FileName));
    }

    private sealed record Granted(RegistrationAccess? Access, StoreRegistrationResult<StoreRegistrationResponse>? Failure);

    private async Task<Granted> ResolveEditableAsync(DocumentAccess who, CancellationToken cancellationToken)
    {
        var granted = !string.IsNullOrWhiteSpace(who.ApplicantToken)
            ? await access.ForApplicantOwnAsync(who.ApplicantToken, cancellationToken)
            : who.RegistrationId is { } id
                ? await access.ForAdminAsync(id, cancellationToken)
                : new RegistrationAccess(null, "", StoreRegistrationOutcome.Unauthorized, RegistrationAccessResolver.SessionExpired);

        if (!granted.Allowed) return new(null, new(granted.Failure, Message: granted.Message));
        if (granted.Registration!.Status is not (StoreRegistrationStatus.Draft or StoreRegistrationStatus.NeedsInfo))
        {
            return new(null, new(StoreRegistrationOutcome.Conflict, Message: "Documents can only be changed while the application is a draft or waiting for more information."));
        }

        return new(granted, null);
    }

    /// <summary>Reads at most <paramref name="limit"/> bytes; returns null when the stream has more.</summary>
    private static async Task<byte[]?> ReadLimitedAsync(Stream stream, long limit, CancellationToken cancellationToken)
    {
        using var buffer = new MemoryStream();
        var chunk = new byte[81920];
        int read;
        while ((read = await stream.ReadAsync(chunk, cancellationToken)) > 0)
        {
            if (buffer.Length + read > limit) return null;
            buffer.Write(chunk, 0, read);
        }

        return buffer.ToArray();
    }
}
