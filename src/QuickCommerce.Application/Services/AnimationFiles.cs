using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace QuickCommerce.Application.Services;

/// <summary>
/// What an uploaded file is like. Width, height and seconds are 0 when they are not read (pictures and video);
/// <paramref name="SuggestedColor"/> is a background taken from a Lottie file, or null.
/// </summary>
public sealed record AnimationInfo(int Width, int Height, double Seconds, string? SuggestedColor);

/// <summary>An accepted upload: what to keep (a .lottie package is unpacked into its .json) and under which extension.</summary>
public sealed record AcceptedAnimation(byte[] Content, string Extension, AnimationInfo Info);

/// <summary>
/// What may move on the welcome screen and the festival header: Lottie (.json or .lottie), GIF, WebP, PNG, JPEG and MP4. A file is known by its
/// contents, never by its name. A Lottie file is accepted only when it is complete in itself: no linked pictures or fonts (the apps would fetch
/// them from elsewhere) and no expressions (script inside the file).
/// </summary>
public static partial class AnimationFiles
{
    public const string Folder = "animations";
    /// <summary>The largest Lottie file (after unpacking a .lottie).</summary>
    public const int MaxBytes = 500 * 1024;
    public const int MaxPictureBytes = 2 * 1024 * 1024;
    public const int MaxVideoBytes = 5 * 1024 * 1024;
    public const int MaxSeconds = 10;
    private const int MaxSide = 4096;

    [GeneratedRegex("^/media/animations/[a-z0-9-]{1,80}\\.(json|gif|png|jpg|webp|mp4)$")]
    private static partial Regex OwnPath();

    [GeneratedRegex("^#[0-9A-Fa-f]{6}$")]
    private static partial Regex Color();

    public static bool IsOwnPath(string? path) => path is not null && OwnPath().IsMatch(path);

    /// <summary>Why an animation address or its colour cannot be saved, or null. Both may be empty.</summary>
    public static string? Problem(string? url, string? color) =>
        !string.IsNullOrWhiteSpace(url) && !IsOwnPath(url.Trim()) ? "Upload the animation first and use the path it returns" :
        !string.IsNullOrWhiteSpace(color) && !Color().IsMatch(color.Trim()) ? "The animation background must be a colour like #B71C1C" : null;

    private const string Unknown = "Use a Lottie (.json or .lottie), GIF, WebP, PNG, JPEG or MP4 file.";

    /// <summary>Decides what an upload is from its contents: either why it is refused, or what to keep.</summary>
    public static (string? Problem, AcceptedAnimation? File) Accept(byte[] content)
    {
        if (content.Length == 0)
        {
            return (Unknown, null);
        }

        if (Starts(content, 0, "PK\u0003\u0004"))
        {
            var (unpacked, packed) = Unpack(content);
            return packed is null ? (unpacked, null) : Lottie(packed);
        }

        var picture = Starts(content, 0, "GIF87a") || Starts(content, 0, "GIF89a") ? "gif"
            : Starts(content, 0, "RIFF") && Starts(content, 8, "WEBP") ? "webp"
            : content.Length > 8 && content[0] == 0x89 && Starts(content, 1, "PNG") ? "png"
            : content.Length > 3 && content[0] == 0xFF && content[1] == 0xD8 && content[2] == 0xFF ? "jpg"
            : null;
        if (picture is not null)
        {
            return content.Length > MaxPictureBytes ? ($"A picture or GIF must be {MaxPictureBytes / 1024 / 1024} MB or smaller.", null) : Kept(content, picture);
        }

        if (Starts(content, 4, "ftyp"))
        {
            // The same box starts HEIC pictures, which phones cannot be relied on to show.
            if (Starts(content, 8, "heic") || Starts(content, 8, "heix") || Starts(content, 8, "mif1") || Starts(content, 8, "avif"))
            {
                return (Unknown, null);
            }

            return content.Length > MaxVideoBytes ? ($"A video must be {MaxVideoBytes / 1024 / 1024} MB or smaller.", null) : Kept(content, "mp4");
        }

        var first = content.FirstOrDefault(value => value is not (0x20 or 0x09 or 0x0A or 0x0D or 0xEF or 0xBB or 0xBF));
        return first == '{' ? Lottie(content) : (Unknown, null);

        static (string?, AcceptedAnimation?) Kept(byte[] bytes, string extension) => (null, new AcceptedAnimation(bytes, extension, new AnimationInfo(0, 0, 0, null)));

        static (string?, AcceptedAnimation?) Lottie(byte[] bytes)
        {
            var (problem, info) = Inspect(bytes);
            return info is null ? (problem, null) : (null, new AcceptedAnimation(bytes, "json", info));
        }
    }

    private static bool Starts(byte[] content, int at, string text) =>
        content.Length >= at + text.Length && text.Select((letter, i) => content[at + i] == (byte)letter).All(same => same);

    /// <summary>
    /// A .lottie file is a zip holding the animation under animations/ and its pictures under images/. The pictures are put inside the
    /// animation, so one file is kept. Nothing is written to disk and no entry is read past the size limit.
    /// </summary>
    private static (string? Problem, byte[]? Content) Unpack(byte[] content)
    {
        const string Bad = "That .lottie file could not be read.";
        if (content.Length > MaxBytes)
        {
            return ($"A Lottie file must be {MaxBytes / 1024} KB or smaller.", null);
        }

        try
        {
            using var zip = new ZipArchive(new MemoryStream(content), ZipArchiveMode.Read);
            var animation = zip.Entries
                .Where(entry => entry.FullName.EndsWith(".json", StringComparison.OrdinalIgnoreCase) &&
                    (entry.FullName.StartsWith("animations/", StringComparison.Ordinal) || entry.FullName.StartsWith("a/", StringComparison.Ordinal)))
                .OrderBy(entry => entry.FullName, StringComparer.Ordinal)
                .FirstOrDefault();
            if (animation is null || Read(animation) is not { } json || JsonNode.Parse(json, documentOptions: new JsonDocumentOptions { MaxDepth = 128 }) is not JsonObject root)
            {
                return (Bad, null);
            }

            var total = json.Length;
            foreach (var asset in (root["assets"] as JsonArray)?.OfType<JsonObject>() ?? [])
            {
                if (asset["p"] is not JsonValue value || !value.TryGetValue(out string? name) || name.Length == 0 || name.StartsWith("data:", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                var file = Path.GetFileName(name);
                var type = Path.GetExtension(file).ToLowerInvariant() switch { ".png" => "png", ".jpg" or ".jpeg" => "jpeg", ".webp" => "webp", _ => null };
                var entry = zip.GetEntry("images/" + file) ?? zip.GetEntry("i/" + file);
                if (type is null || entry is null || Read(entry) is not { } bytes)
                {
                    continue; // left as a link, which the check refuses
                }

                total += bytes.Length * 4 / 3;
                if (total > MaxBytes)
                {
                    return ($"A Lottie file must be {MaxBytes / 1024} KB or smaller.", null);
                }

                asset["u"] = string.Empty;
                asset["p"] = $"data:image/{type};base64,{Convert.ToBase64String(bytes)}";
                asset["e"] = 1;
            }

            return (null, Encoding.UTF8.GetBytes(root.ToJsonString()));
        }
        catch (Exception ex) when (ex is InvalidDataException or JsonException or IOException)
        {
            return (Bad, null);
        }

        static byte[]? Read(ZipArchiveEntry entry)
        {
            // The sizes a zip states cannot be trusted, so reading stops at the limit.
            using var stream = entry.Open();
            var buffer = new byte[MaxBytes + 1];
            var length = stream.ReadAtLeast(buffer, buffer.Length, throwOnEndOfStream: false);
            return length > MaxBytes ? null : buffer[..length];
        }
    }

    /// <summary>Reads a Lottie file: either why it is refused, or what it is like.</summary>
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
