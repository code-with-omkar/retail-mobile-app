using System.Text.RegularExpressions;
using QuickCommerce.Application.Interfaces;

namespace QuickCommerce.Infrastructure.Documents;

/// <summary>Configuration section "DocumentStorage".</summary>
public sealed class DocumentStorageSettings
{
    public const string SectionName = "DocumentStorage";

    /// <summary>Folder for uploaded documents. Keep it outside the web root, on persistent storage that is shared by every instance.</summary>
    public string RootPath { get; set; } = "";
}

/// <summary>
/// Stores each document as one encrypted file named by a server-generated key. Keys are checked against a strict pattern before
/// they touch the file system, so a caller can never reach outside the root folder. Swap this for a blob-storage implementation
/// of <see cref="IDocumentStorage"/> when files must live off the web server.
/// </summary>
public sealed partial class FileSystemDocumentStorage(DocumentStorageSettings settings, ISensitiveDataProtector protector) : IDocumentStorage
{
    [GeneratedRegex("^[0-9a-f]{32}$")] private static partial Regex KeyPattern();

    public async Task SaveAsync(string key, byte[] content, CancellationToken cancellationToken = default)
    {
        var path = PathFor(key);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temp = path + ".tmp";
        await File.WriteAllBytesAsync(temp, protector.ProtectBytes(content), cancellationToken);
        File.Move(temp, path, overwrite: true);
    }

    public async Task<byte[]?> ReadAsync(string key, CancellationToken cancellationToken = default)
    {
        var path = PathFor(key);
        return File.Exists(path) ? protector.UnprotectBytes(await File.ReadAllBytesAsync(path, cancellationToken)) : null;
    }

    public Task DeleteAsync(string key, CancellationToken cancellationToken = default)
    {
        var path = PathFor(key);
        if (File.Exists(path)) File.Delete(path);
        return Task.CompletedTask;
    }

    private string PathFor(string key)
    {
        if (!KeyPattern().IsMatch(key)) throw new ArgumentException("Invalid document key.", nameof(key));
        if (string.IsNullOrWhiteSpace(settings.RootPath)) throw new InvalidOperationException("DocumentStorage:RootPath is not configured.");
        return Path.Combine(Path.GetFullPath(settings.RootPath), key[..2], key + ".bin");
    }
}
