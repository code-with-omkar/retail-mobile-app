using System.IO.Compression;
using System.Text;
using QuickCommerce.Application.Services;
using Xunit;

namespace QuickCommerce.Tests;

/// <summary>What is accepted as a Lottie animation, and the background colour suggested from it.</summary>
public sealed class AnimationTests
{
    private static string Lottie(string layers = """[{"ty":4,"shapes":[{"ty":"fl","c":{"a":0,"k":[0.5,0,0,1]}}],"ks":{"o":{"a":1,"k":[{"o":{"x":[0.1],"y":[0.2]}}]}}}]""", string extra = "", int frames = 90) =>
        $$"""{"v":"5.7.0","w":1080,"h":1920,"fr":30,"ip":0,"op":{{frames}},"layers":{{layers}}{{extra}}}""";

    private static (string? Problem, AnimationInfo? Info) Inspect(string json) => AnimationFiles.Inspect(Encoding.UTF8.GetBytes(json));

    [Fact]
    public void A_complete_animation_is_read_with_its_size_length_and_fill_colour()
    {
        var (problem, info) = Inspect(Lottie());

        Assert.Null(problem);
        Assert.Equal(new AnimationInfo(1080, 1920, 3, "#800000"), info);
    }

    [Fact]
    public void A_solid_layer_at_the_back_names_the_colour_and_embedded_pictures_are_fine()
    {
        var info = Inspect(Lottie("""[{"ty":4,"shapes":[{"ty":"fl","c":{"k":[0,1,0]}}]},{"ty":1,"sc":"#0b6e79"}]""", ""","assets":[{"p":"data:image/png;base64,AAAA","e":1},{"id":"comp","layers":[]}]""")).Info;

        Assert.Equal("#0B6E79", info!.SuggestedColor);
    }

    [Theory]
    [InlineData("not json", "not a Lottie")]
    [InlineData("[1,2]", "not a Lottie")]
    [InlineData("{\"w\":10}", "not a Lottie")]
    public void Anything_else_is_refused(string json, string reason) => Assert.Contains(reason, Inspect(json).Problem);

    [Fact]
    public void Scripts_links_long_and_huge_files_are_refused()
    {
        Assert.Contains("expressions", Inspect(Lottie("""[{"ks":{"r":{"a":0,"k":0,"x":"var $bm_rt; time*10"}}}]""")).Problem);
        Assert.Contains("links", Inspect(Lottie(extra: ""","assets":[{"u":"https://x.example/","p":"a.png"}]""")).Problem);
        Assert.Contains("links", Inspect(Lottie(extra: ""","fonts":{"list":[{"fPath":"https://x.example/f.ttf"}]}""")).Problem);
        Assert.Contains("seconds", Inspect(Lottie(frames: 301)).Problem);
        Assert.Contains("KB", AnimationFiles.Inspect(new byte[AnimationFiles.MaxBytes + 1]).Problem);
        Assert.Contains("not a Lottie", Inspect(Lottie("[]")).Problem);
    }

    [Theory]
    [InlineData(null, null, true)]
    [InlineData("/media/animations/abc123.json", "#B71C1C", true)]
    [InlineData("https://evil.example/a.json", null, false)]
    [InlineData("/media/offers/a.json", null, false)]
    [InlineData("/media/animations/abc.mp4", null, true)]
    [InlineData("/media/animations/abc.gif", "#000000", true)]
    [InlineData("/media/animations/abc.exe", null, false)]
    [InlineData("/media/animations/../x.json", null, false)]
    [InlineData("/media/animations/abc.json", "red", false)]
    public void Only_our_own_files_and_real_colours_are_saved(string? url, string? color, bool fine) => Assert.Equal(fine, AnimationFiles.Problem(url, color) is null);

    private static byte[] Bytes(string start, int length = 64) => [.. start.Select(letter => (byte)letter), .. new byte[length]];

    [Theory]
    [InlineData("GIF89a", "gif")]
    [InlineData("RIFF....WEBPVP8X", "webp")]
    [InlineData("\u0089PNG\r\n", "png")]
    [InlineData("\u00ff\u00d8\u00ff\u00e0", "jpg")]
    [InlineData("....ftypisom", "mp4")]
    public void Pictures_and_video_are_known_by_their_contents(string start, string extension)
    {
        var content = Bytes(start);

        var (problem, file) = AnimationFiles.Accept(content);

        Assert.Null(problem);
        Assert.Equal((extension, content), (file!.Extension, file.Content));
    }

    [Theory]
    [InlineData("MZ executable", "Use a Lottie")]
    [InlineData("<svg onload=alert(1)>", "Use a Lottie")]
    [InlineData("....ftypheic", "Use a Lottie")]
    [InlineData("", "Use a Lottie")]
    public void Other_files_are_refused(string start, string reason) => Assert.Contains(reason, AnimationFiles.Accept(Bytes(start, 0)).Problem);

    [Fact]
    public void Each_kind_has_its_size_limit()
    {
        Assert.Contains("2 MB", AnimationFiles.Accept(Bytes("GIF89a", AnimationFiles.MaxPictureBytes)).Problem);
        Assert.Contains("5 MB", AnimationFiles.Accept(Bytes("....ftypisom", AnimationFiles.MaxVideoBytes)).Problem);
        Assert.Null(AnimationFiles.Accept(Bytes("....ftypisom", 3 * 1024 * 1024)).Problem);
    }

    private static byte[] Zip(params (string Name, string Content)[] entries)
    {
        using var buffer = new MemoryStream();
        using (var zip = new ZipArchive(buffer, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var (name, content) in entries)
            {
                using var writer = new StreamWriter(zip.CreateEntry(name).Open());
                writer.Write(content);
            }
        }

        return buffer.ToArray();
    }

    [Fact]
    public void A_dotlottie_package_is_unpacked_with_its_pictures_inside()
    {
        var packed = Zip(("manifest.json", "{}"), ("animations/main.json", Lottie(extra: ""","assets":[{"u":"/images/","p":"star.png"}]""")), ("images/star.png", "abc"));

        var (problem, file) = AnimationFiles.Accept(packed);

        Assert.Null(problem);
        Assert.Equal("json", file!.Extension);
        Assert.Contains("data:image/png;base64,YWJj", Encoding.UTF8.GetString(file.Content));
        Assert.Equal(1080, file.Info.Width);
    }

    [Fact]
    public void A_package_with_no_animation_a_missing_picture_a_script_or_a_huge_entry_is_refused()
    {
        Assert.Contains("could not be read", AnimationFiles.Accept(Zip(("manifest.json", "{}"))).Problem);
        Assert.Contains("links", AnimationFiles.Accept(Zip(("animations/a.json", Lottie(extra: ""","assets":[{"p":"gone.png"}]""")))).Problem);
        Assert.Contains("expressions", AnimationFiles.Accept(Zip(("animations/a.json", Lottie("""[{"ks":{"r":{"x":"time"}}}]""")))).Problem);
        // Small when packed, far over the limit when opened.
        Assert.Contains("could not be read", AnimationFiles.Accept(Zip(("animations/a.json", new string(' ', 5_000_000)))).Problem);
        Assert.Contains("could not be read", AnimationFiles.Accept(Bytes("PK\u0003\u0004 broken")).Problem);
    }
}
