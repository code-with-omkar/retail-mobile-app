using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;
using QuickCommerce.Application.Interfaces;
using QuickCommerce.Application.Services;

namespace QuickCommerce.Infrastructure.Security;

/// <summary>
/// Asks MSG91 whether an access token from its OTP widget is genuine, and for which number. The documentation does not fix where the number
/// appears in the answer, so the known places are read, then the token itself (which MSG91 has just accepted). With no clear number the answer
/// is "not proven". The auth key, the token and the number are never logged.
/// </summary>
public sealed partial class Msg91WidgetVerifier(HttpClient http, Msg91WidgetSettings settings, ILogger<Msg91WidgetVerifier> log) : IPhoneTokenVerifier
{
    private const string Url = "https://control.msg91.com/api/v5/widget/verifyAccessToken";
    private static readonly string[] Places = ["message", "mobile", "identifier"];

    [GeneratedRegex("^\\+?[0-9]{10,13}$")]
    private static partial Regex Number();

    public async Task<string?> VerifiedPhoneAsync(string accessToken, CancellationToken cancellationToken = default)
    {
        using var response = await http.PostAsJsonAsync(Url, new Dictionary<string, string> { ["authkey"] = settings.AuthKey, ["access-token"] = accessToken }, cancellationToken);
        if ((int)response.StatusCode >= 500)
        {
            throw new HttpRequestException($"MSG91 answered {(int)response.StatusCode} to a token check.");
        }

        using var body = Parse(await response.Content.ReadAsStringAsync(cancellationToken));
        if (!response.IsSuccessStatusCode || body is null || body.RootElement.ValueKind != JsonValueKind.Object
            || !string.Equals(Text(body.RootElement, "type"), "success", StringComparison.OrdinalIgnoreCase))
        {
            var root = body is { RootElement.ValueKind: JsonValueKind.Object } ? body.RootElement : (JsonElement?)null;
            log.LogWarning("MSG91 did not accept a phone access token (status {Status}, code {Code}, reason {Reason}). Code 418 means this server's IP address is not allowed for the auth key.",
                (int)response.StatusCode, Safe(root, "code"), Safe(root, "message"));
            return null;
        }

        var phone = Find(body.RootElement);
        if (phone is null && body.RootElement.TryGetProperty("data", out var data) && data.ValueKind == JsonValueKind.Object)
        {
            phone = Find(data);
        }

        if (phone is null)
        {
            using var claims = Parse(Payload(accessToken));
            phone = claims is { RootElement.ValueKind: JsonValueKind.Object } ? Find(claims.RootElement) : null;
        }

        if (phone is null)
        {
            // Only the field names, so the place of the number can be added here.
            log.LogWarning("MSG91 accepted a token but no number was found. Fields in the answer: {Fields}",
                string.Join(", ", body.RootElement.EnumerateObject().Select(property => property.Name)));
        }

        return phone;
    }

    /// <summary>MSG91's short reason, without anything that could be a number, key or token.</summary>
    private static string Safe(JsonElement? element, string name)
    {
        if (element is not { } found || !found.TryGetProperty(name, out var value))
        {
            return "none";
        }

        var text = value.ValueKind == JsonValueKind.String ? value.GetString() ?? "" : value.GetRawText();
        return string.Join(' ', text.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(word => Secretive().IsMatch(word) ? "<hidden>" : word)) is { Length: > 0 } clean
            ? clean[..Math.Min(clean.Length, 120)]
            : "none";
    }

    /// <summary>Six or more digits together, or a long word that mixes digits in.</summary>
    [GeneratedRegex("[0-9]{6,}|^(?=.*[0-9]).{20,}$")]
    private static partial Regex Secretive();

    private static string? Find(JsonElement element) => Places
        .Select(name => Text(element, name))
        .Where(value => value is not null && Number().IsMatch(value))
        .Select(Phones.ToE164)
        .FirstOrDefault(value => value is not null);

    private static string? Text(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString()?.Trim() : null;

    private static JsonDocument? Parse(string json)
    {
        try
        {
            return string.IsNullOrWhiteSpace(json) ? null : JsonDocument.Parse(json);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>The readable middle part of a JSON web token, or empty.</summary>
    private static string Payload(string token)
    {
        var parts = token.Split('.');
        if (parts.Length != 3)
        {
            return "";
        }

        var text = parts[1].Replace('-', '+').Replace('_', '/');
        try
        {
            return Encoding.UTF8.GetString(Convert.FromBase64String(text.PadRight(text.Length + (4 - text.Length % 4) % 4, '=')));
        }
        catch (FormatException)
        {
            return "";
        }
    }
}

/// <summary>Configuration section "Otp:Msg91Widget". The auth key is a server secret; the widget id and token are given to the app.</summary>
public sealed class Msg91WidgetSettings
{
    public const string SectionName = "Otp:Msg91Widget";

    public string WidgetId { get; set; } = "";

    /// <summary>The widget's client token ("tokenAuth"). It is not the auth key.</summary>
    public string TokenAuth { get; set; } = "";

    public string AuthKey { get; set; } = "";

    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(WidgetId) || string.IsNullOrWhiteSpace(TokenAuth) || string.IsNullOrWhiteSpace(AuthKey))
        {
            throw new InvalidOperationException("Otp:Msg91Widget:WidgetId, TokenAuth and AuthKey must be configured when Otp:Sender is Msg91Widget.");
        }

        if (string.Equals(TokenAuth.Trim(), AuthKey.Trim(), StringComparison.Ordinal))
        {
            throw new InvalidOperationException("Otp:Msg91Widget:TokenAuth is sent to the app, so it must not be the account's auth key.");
        }
    }
}
