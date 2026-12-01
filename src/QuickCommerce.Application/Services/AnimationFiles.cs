using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace QuickCommerce.Application.Services;

/// <summary>What an uploaded animation is like. <paramref name="SuggestedColor"/> is a background taken from the file, or null.</summary>
public sealed record AnimationInfo(int Width, int Height, double Seconds, string? SuggestedColor);

/// <summary>
/// Lottie (.json) animations. A file is accepted only when it is complete in itself: no linked pictures or fonts (the apps would fetch them
/// from elsewhere) and no expressions (script inside the file).
/// </summary>
public static partial class AnimationFiles
{
    public const string Folder = "animations";
    public const int MaxBytes = 500 * 1024;
    public const int MaxSeconds = 10;
    private const int MaxSide = 4096;

    [GeneratedRegex("^/media/animations/[a-z0-9-]{1,80}\\.json$")]
    private static partial Regex OwnPath();

    [GeneratedRegex("^#[0-9A-Fa-f]{6}$")]
    private static partial Regex Color();

    public static bool IsOwnPath(string? path) => path is not null && OwnPath().IsMatch(path);

    /// <summary>Why an animation address or its colour cannot be saved, or null. Both may be empty.</summary>
    public static string? Problem(string? url, string? color) =>
        !string.IsNullOrWhiteSpace(url) && !IsOwnPath(url.Trim()) ? "Upload the animation first and use the path it returns" :
        !string.IsNullOrWhiteSpace(color) && !Color().IsMatch(color.Trim()) ? "The animation background must be a colour like #B71C1C" : null;

    /// <summary>Reads a file: either why it is refused, or what it is like.</summary>
    public static (string? Problem, AnimationInfo? Info) Inspect(byte[] content)
    {
        if (content.Length is 0 or > MaxBytes)
        {
            return ($"The animation must be {MaxBytes / 1024} KB or smaller.", null);
        }

        const string NotLottie = "That is not a Lottie animation (.json).";
        try
        {
            using var document = JsonDocument.Parse(content, new JsonDocumentOptions { MaxDepth = 128 });
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object || Number(root, "w") is not { } width || Number(root, "h") is not { } height ||
                Number(root, "fr") is not { } rate || Number(root, "ip") is not { } first || Number(root, "op") is not { } last ||
                !root.TryGetProperty("layers", out var layers) || layers.ValueKind != JsonValueKind.Array || layers.GetArrayLength() == 0 ||
                width < 1 || height < 1 || width > MaxSide || height > MaxSide || rate <= 0 || last <= first)
            {
                return (NotLottie, null);
            }

            var seconds = (last - first) / rate;
            if (seconds > MaxSeconds)
            {
                return ($"The animation must be {MaxSeconds} seconds or shorter.", null);
            }

            if (HasExpression(root))
            {
                return ("The animation uses expressions (script), which are not allowed. Export it without them.", null);
            }

            if (HasLinkedFile(root))
            {
                return ("The animation links to pictures or fonts outside the file. Export it with everything included.", null);
            }

            return (null, new AnimationInfo((int)width, (int)height, Math.Round(seconds, 2), Suggest(layers)));
        }
        catch (JsonException)
        {
            return (NotLottie, null);
        }
    }

    private static double? Number(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number ? value.GetDouble() : null;

    /// <summary>An expression is a text under "x"; elsewhere "x" holds numbers (easing curves, split positions).</summary>
    private static bool HasExpression(JsonElement element) => element.ValueKind switch
    {
        JsonValueKind.Object => element.EnumerateObject().Any(property => property.Name == "x" && property.Value.ValueKind == JsonValueKind.String || HasExpression(property.Value)),
        JsonValueKind.Array => element.EnumerateArray().Any(HasExpression),
        _ => false
    };

    private static bool HasLinkedFile(JsonElement root)
    {
        static string Text(JsonElement element, string name) =>
            element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString()! : string.Empty;

        if (root.TryGetProperty("assets", out var assets) && assets.ValueKind == JsonValueKind.Array)
        {
            foreach (var asset in assets.EnumerateArray().Where(item => item.ValueKind == JsonValueKind.Object))
            {
                var file = Text(asset, "p");
                if (file.Length > 0 && !file.StartsWith("data:image/", StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
        }

        return root.TryGetProperty("fonts", out var fonts) && fonts.ValueKind == JsonValueKind.Object &&
            fonts.TryGetProperty("list", out var list) && list.ValueKind == JsonValueKind.Array &&
            list.EnumerateArray().Any(font => font.ValueKind == JsonValueKind.Object && Text(font, "fPath").Length > 0);
    }

    /// <summary>The colour of a solid background layer when there is one, otherwise the fill colour used most.</summary>
    private static string? Suggest(JsonElement layers)
    {
        // The last layer is drawn first, so it is the one at the back.
        foreach (var layer in layers.EnumerateArray().Reverse())
        {
            if (layer.ValueKind == JsonValueKind.Object && Number(layer, "ty") == 1 && layer.TryGetProperty("sc", out var solid) &&
                solid.ValueKind == JsonValueKind.String && Color().IsMatch(solid.GetString()!))
            {
                return solid.GetString()!.ToUpperInvariant();
            }
        }

        var fills = new List<string>();
        Collect(layers, fills);
        return fills.GroupBy(color => color).OrderByDescending(group => group.Count()).Select(group => group.Key).FirstOrDefault();
    }

    private static void Collect(JsonElement element, List<string> fills)
    {
        if (element.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in element.EnumerateArray())
            {
                Collect(item, fills);
            }
        }
        else if (element.ValueKind == JsonValueKind.Object)
        {
            if (element.TryGetProperty("ty", out var type) && type.ValueKind == JsonValueKind.String && type.GetString() == "fl" &&
                element.TryGetProperty("c", out var color) && color.ValueKind == JsonValueKind.Object && color.TryGetProperty("k", out var parts) &&
                parts.ValueKind == JsonValueKind.Array && parts.GetArrayLength() >= 3 && parts.EnumerateArray().All(part => part.ValueKind == JsonValueKind.Number))
            {
                var channel = parts.EnumerateArray().Take(3).Select(part => ((int)Math.Round(Math.Clamp(part.GetDouble(), 0, 1) * 255)).ToString("X2", CultureInfo.InvariantCulture));
                fills.Add("#" + string.Concat(channel));
            }

            foreach (var property in element.EnumerateObject())
            {
                Collect(property.Value, fills);
            }
        }
    }
}
