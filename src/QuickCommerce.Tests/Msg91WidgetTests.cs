using System.Net;
using System.Text;
using Microsoft.Extensions.Logging.Abstractions;
using QuickCommerce.Application.Services;
using QuickCommerce.Infrastructure.Security;
using Xunit;

namespace QuickCommerce.Tests;

/// <summary>Checking an MSG91 widget access token, against a stand-in for MSG91.</summary>
public sealed class Msg91WidgetTests
{
    private sealed class Answer(HttpStatusCode status, string body) : HttpMessageHandler
    {
        public string Sent { get; private set; } = "";
        public Uri? To { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            To = request.RequestUri;
            Sent = await request.Content!.ReadAsStringAsync(cancellationToken);
            return new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
        }
    }

    private static Msg91WidgetVerifier Verifier(Answer answer) =>
        new(new HttpClient(answer), new Msg91WidgetSettings { WidgetId = "w", TokenAuth = "client", AuthKey = "server-key" }, NullLogger<Msg91WidgetVerifier>.Instance);

    private static string Token(string payload) => $"head.{Convert.ToBase64String(Encoding.UTF8.GetBytes(payload)).TrimEnd('=').Replace('+', '-').Replace('/', '_')}.signature";

    [Fact]
    public async Task The_key_and_the_token_go_to_MSG91_and_the_number_comes_back()
    {
        var answer = new Answer(HttpStatusCode.OK, """{"type":"success","message":"919876543210"}""");

        var phone = await Verifier(answer).VerifiedPhoneAsync("the-token");

        Assert.Equal("+919876543210", phone);
        Assert.Equal("https://control.msg91.com/api/v5/widget/verifyAccessToken", answer.To!.ToString());
        Assert.Contains("\"authkey\":\"server-key\"", answer.Sent);
        Assert.Contains("\"access-token\":\"the-token\"", answer.Sent);
    }

    [Theory]
    [InlineData("""{"type":"success","mobile":"919876543210","message":"verified"}""")]
    [InlineData("""{"type":"success","data":{"identifier":"+919876543210"}}""")]
    public async Task The_number_is_found_in_the_other_known_places(string body) =>
        Assert.Equal("+919876543210", await Verifier(new Answer(HttpStatusCode.OK, body)).VerifiedPhoneAsync("t"));

    [Fact]
    public async Task The_number_inside_an_accepted_token_is_used_when_the_answer_has_none() =>
        Assert.Equal("+919876543210", await Verifier(new Answer(HttpStatusCode.OK, """{"type":"success","message":"Verified"}"""))
            .VerifiedPhoneAsync(Token("""{"mobile":"919876543210"}""")));

    [Theory]
    [InlineData(HttpStatusCode.OK, """{"type":"error","message":"919876543210"}""")]
    [InlineData(HttpStatusCode.OK, """{"type":"success","message":"abc9876543210def"}""")]
    [InlineData(HttpStatusCode.OK, """{"type":"success"}""")]
    [InlineData(HttpStatusCode.OK, "not json")]
    [InlineData(HttpStatusCode.OK, "[]")]
    [InlineData(HttpStatusCode.Unauthorized, """{"type":"success","message":"919876543210"}""")]
    public async Task Anything_unclear_proves_nothing(HttpStatusCode status, string body) =>
        Assert.Null(await Verifier(new Answer(status, body)).VerifiedPhoneAsync(Token("""{"requestId":"123"}""")));

    private sealed class Lines : Microsoft.Extensions.Logging.ILogger<Msg91WidgetVerifier>
    {
        public List<string> Written { get; } = [];
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(Microsoft.Extensions.Logging.LogLevel logLevel) => true;
        public void Log<TState>(Microsoft.Extensions.Logging.LogLevel logLevel, Microsoft.Extensions.Logging.EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Written.Add(formatter(state, exception));
    }

    [Fact]
    public async Task The_reason_for_a_refusal_is_logged_without_numbers_keys_or_tokens()
    {
        var lines = new Lines();
        var answer = new Answer(HttpStatusCode.OK, """{"type":"error","code":"418","message":"AuthenticationFailure for 919876543210 key 123456Abcdefghijklmnopqrst"}""");
        var verifier = new Msg91WidgetVerifier(new HttpClient(answer), new Msg91WidgetSettings { WidgetId = "w", TokenAuth = "client", AuthKey = "server-key" }, lines);

        Assert.Null(await verifier.VerifiedPhoneAsync("the-token"));

        var line = Assert.Single(lines.Written);
        Assert.Contains("418", line);
        Assert.Contains("AuthenticationFailure for <hidden> key <hidden>", line);
        Assert.DoesNotContain("server-key", line);
        Assert.DoesNotContain("the-token", line);
    }

    [Fact]
    public async Task A_refused_token_is_never_read_for_its_number() =>
        Assert.Null(await Verifier(new Answer(HttpStatusCode.OK, """{"type":"error"}""")).VerifiedPhoneAsync(Token("""{"mobile":"919876543210"}""")));

    [Fact]
    public async Task MSG91_being_down_is_an_error_and_not_a_refusal() =>
        await Assert.ThrowsAsync<HttpRequestException>(() => Verifier(new Answer(HttpStatusCode.BadGateway, "")).VerifiedPhoneAsync("t"));

    [Theory]
    [InlineData("", "client", "key")]
    [InlineData("w", "", "key")]
    [InlineData("w", "client", "")]
    [InlineData("w", "same", "same")]
    public void Incomplete_or_mixed_up_settings_stop_the_start(string widget, string client, string key) =>
        Assert.Throws<InvalidOperationException>(() => new Msg91WidgetSettings { WidgetId = widget, TokenAuth = client, AuthKey = key }.Validate());

    [Fact]
    public void The_widget_is_a_sender_in_any_environment()
    {
        var settings = new OtpSettings { Sender = "msg91widget" };

        settings.ResolveSender(development: false);

        Assert.Equal(OtpSettings.Msg91Widget, settings.Sender);
        Assert.True(settings.Enabled);
        Assert.True(settings.UsesWidget);
    }
}
