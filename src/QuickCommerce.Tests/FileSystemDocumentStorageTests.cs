using QuickCommerce.Infrastructure.Documents;
using Xunit;

namespace QuickCommerce.Tests;

public sealed class FileSystemDocumentStorageTests : IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), "qc-doc-test-" + Guid.NewGuid().ToString("N"));
    private FileSystemDocumentStorage Storage => new(new DocumentStorageSettings { RootPath = root }, new ReversibleProtector());

    public void Dispose() { if (Directory.Exists(root)) Directory.Delete(root, recursive: true); }

    [Fact]
    public async Task Files_round_trip_and_are_not_stored_in_clear()
    {
        var key = Guid.NewGuid().ToString("N");
        var content = Onboarding.Pdf;
        await Storage.SaveAsync(key, content);

        var onDisk = await File.ReadAllBytesAsync(Directory.GetFiles(root, "*.bin", SearchOption.AllDirectories).Single());
        Assert.NotEqual(content, onDisk);
        Assert.Equal(content, await Storage.ReadAsync(key));
    }

    [Fact]
    public async Task Reading_a_missing_file_gives_null_and_deleting_removes_it()
    {
        var key = Guid.NewGuid().ToString("N");
        Assert.Null(await Storage.ReadAsync(key));
        await Storage.SaveAsync(key, Onboarding.Png);
        await Storage.DeleteAsync(key);
        Assert.Null(await Storage.ReadAsync(key));
        await Storage.DeleteAsync(key); // deleting twice is fine
    }

    [Theory]
    [InlineData("../../etc/passwd")]
    [InlineData("..\\secret")]
    [InlineData("")]
    [InlineData("ABCDEF0123456789ABCDEF0123456789")]
    [InlineData("0123456789abcdef0123456789abcde")]
    [InlineData("0123456789abcdef0123456789abcdef.bin")]
    public async Task Keys_that_could_escape_the_folder_are_refused(string key)
    {
        await Assert.ThrowsAsync<ArgumentException>(() => Storage.SaveAsync(key, Onboarding.Pdf));
        await Assert.ThrowsAsync<ArgumentException>(() => Storage.ReadAsync(key));
        await Assert.ThrowsAsync<ArgumentException>(() => Storage.DeleteAsync(key));
    }
}
