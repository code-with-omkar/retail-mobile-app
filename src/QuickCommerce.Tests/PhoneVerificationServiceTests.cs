using QuickCommerce.Application.Services;
using QuickCommerce.Domain;
using Xunit;

namespace QuickCommerce.Tests;

public sealed class PhoneVerificationServiceTests
{
    private sealed class Harness
    {
        public FakePhoneStore Store { get; } = new();
        public FakeSms Sms { get; } = new();
        public TestClock Clock { get; } = new(new DateTimeOffset(2026, 12, 22, 10, 0, 0, TimeSpan.Zero));
        public StoreOnboardingSettings Settings { get; } = new();
        public PhoneVerificationService Service { get; }

        public Harness() => Service = new(Store, Sms, Settings, new AccountSettings { ResetCodeKey = "unit-test-reset-code-key-0123456789abcdef" }, Clock);
    }

    [Fact]
    public async Task A_code_is_sent_and_only_its_keyed_hash_is_stored()
    {
        var h = new Harness();
        var result = await h.Service.RequestCodeAsync("98765 43210", "1.2.3.4");

        Assert.True(result.Succeeded, result.Message);
        Assert.Matches(@"^\d{6} is your quickcart", h.Sms.Sent.Single().Text);
        Assert.Equal("9876543210", h.Sms.Sent.Single().Phone);
        var row = h.Store.Rows.Single();
        Assert.DoesNotContain(h.Sms.LastCode, row.CodeHash);
        Assert.Equal(64, row.CodeHash.Length);
    }

    [Fact]
    public async Task The_right_code_gives_a_session_token_that_resolves_to_the_phone()
    {
        var h = new Harness();
        await h.Service.RequestCodeAsync("9876543210", null);

        var verified = await h.Service.VerifyAsync("98765-43210", h.Sms.LastCode);

        Assert.True(verified.Succeeded, verified.Message);
        Assert.Equal("9876543210", verified.Value!.Phone);
        Assert.Equal("9876543210", await h.Service.ResolvePhoneAsync(verified.Value.Token));
        Assert.DoesNotContain(verified.Value.Token, h.Store.Rows.Single().TokenHash);
        Assert.Null(await h.Service.ResolvePhoneAsync("not-a-token"));
        Assert.Null(await h.Service.ResolvePhoneAsync(null));
    }

    [Fact]
    public async Task A_code_works_once()
    {
        var h = new Harness();
        await h.Service.RequestCodeAsync("9876543210", null);
        var code = h.Sms.LastCode;

        Assert.True((await h.Service.VerifyAsync("9876543210", code)).Succeeded);
        Assert.False((await h.Service.VerifyAsync("9876543210", code)).Succeeded);
    }

    [Fact]
    public async Task A_code_for_one_number_does_not_unlock_another()
    {
        var h = new Harness();
        await h.Service.RequestCodeAsync("9876543210", null);
        await h.Service.RequestCodeAsync("9123456780", null);
        var codeForFirst = h.Sms.Sent[0].Text[..6];

        Assert.False((await h.Service.VerifyAsync("9123456780", codeForFirst)).Succeeded);
    }

    [Fact]
    public async Task Wrong_guesses_are_limited_and_then_even_the_right_code_is_refused()
    {
        var h = new Harness();
        await h.Service.RequestCodeAsync("9876543210", null);
        var code = h.Sms.LastCode;
        var wrong = code == "000000" ? "111111" : "000000";

        for (var i = 0; i < h.Settings.MaxOtpAttempts; i++) Assert.False((await h.Service.VerifyAsync("9876543210", wrong)).Succeeded);

        Assert.False((await h.Service.VerifyAsync("9876543210", code)).Succeeded);
    }

    [Fact]
    public async Task A_code_expires()
    {
        var h = new Harness();
        await h.Service.RequestCodeAsync("9876543210", null);
        var code = h.Sms.LastCode;
        h.Clock.Advance(TimeSpan.FromMinutes(h.Settings.OtpLifetimeMinutes + 1));

        Assert.False((await h.Service.VerifyAsync("9876543210", code)).Succeeded);
    }

    [Fact]
    public async Task Asking_for_a_new_code_cancels_the_old_one()
    {
        var h = new Harness();
        await h.Service.RequestCodeAsync("9876543210", null);
        var first = h.Sms.LastCode;
        await h.Service.RequestCodeAsync("9876543210", null);
        var second = h.Sms.LastCode;

        if (first != second) Assert.False((await h.Service.VerifyAsync("9876543210", first)).Succeeded);
        Assert.True((await h.Service.VerifyAsync("9876543210", second)).Succeeded);
    }

    [Fact]
    public async Task Code_requests_per_number_are_limited_per_hour()
    {
        var h = new Harness();
        for (var i = 0; i < h.Settings.MaxOtpRequestsPerHour; i++) Assert.True((await h.Service.RequestCodeAsync("9876543210", null)).Succeeded);

        var blocked = await h.Service.RequestCodeAsync("9876543210", null);
        Assert.Equal(QuickCommerce.Application.Interfaces.StoreRegistrationOutcome.Invalid, blocked.Outcome);
        Assert.Equal(h.Settings.MaxOtpRequestsPerHour, h.Sms.Sent.Count);

        h.Clock.Advance(TimeSpan.FromMinutes(61));
        Assert.True((await h.Service.RequestCodeAsync("9876543210", null)).Succeeded);
    }

    [Fact]
    public async Task The_session_token_expires()
    {
        var h = new Harness();
        await h.Service.RequestCodeAsync("9876543210", null);
        var token = (await h.Service.VerifyAsync("9876543210", h.Sms.LastCode)).Value!.Token;

        h.Clock.Advance(TimeSpan.FromMinutes(h.Settings.ApplicantSessionMinutes + 1));
        Assert.Null(await h.Service.ResolvePhoneAsync(token));
    }

    [Fact]
    public async Task Bad_numbers_and_missing_sms_are_reported_without_sending()
    {
        var h = new Harness();
        Assert.False((await h.Service.RequestCodeAsync("123", null)).Succeeded);
        h.Sms.IsAvailable = false;
        var unavailable = await h.Service.RequestCodeAsync("9876543210", null);
        Assert.False(unavailable.Succeeded);
        Assert.Contains("not available", unavailable.Message);
        Assert.Empty(h.Sms.Sent);
        Assert.False((await h.Service.VerifyAsync("9876543210", "12")).Succeeded);
    }
}
