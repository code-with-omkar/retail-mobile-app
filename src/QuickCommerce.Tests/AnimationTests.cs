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
    [InlineData("/media/animations/../x.json", null, false)]
    [InlineData("/media/animations/abc.json", "red", false)]
    public void Only_our_own_files_and_real_colours_are_saved(string? url, string? color, bool fine) => Assert.Equal(fine, AnimationFiles.Problem(url, color) is null);
}
