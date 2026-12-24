using Microsoft.Extensions.Logging.Abstractions;
using QuickCommerce.Application.Interfaces;
using QuickCommerce.Application.Services;
using QuickCommerce.Domain;
using Xunit;

namespace QuickCommerce.Tests;

public sealed class StoreRegistrationNotifierTests
{
    private sealed class CapturingEmail : IEmailSender
    {
        public List<EmailMessage> Sent { get; } = [];
        public bool Fail { get; set; }
        public Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default)
        {
            if (Fail) throw new InvalidOperationException("smtp down");
            Sent.Add(message);
            return Task.CompletedTask;
        }
    }

    private sealed class ThrowingSms : ISmsSender
    {
        public bool IsAvailable => true;
        public Task SendAsync(string toPhone, string text, CancellationToken cancellationToken = default) => throw new InvalidOperationException("provider down");
    }

    private static StoreRegistration Registration(StoreRegistrationStatus status, string? note = null, string? email = "owner@example.com", string? phone = "9876543210") => new()
    {
        ReferenceCode = "SR-ABCD2345", Status = status, ReviewNote = note, OwnerName = "Asha Patil", OwnerPhone = phone, OwnerEmail = email
    };

    private static (StoreRegistrationNotifier Notifier, FakeSms Sms, CapturingEmail Email) Build(StoreOnboardingSettings? settings = null, ISmsSender? sms = null, CapturingEmail? email = null)
    {
        var fakeSms = new FakeSms();
        var mail = email ?? new CapturingEmail();
        return (new StoreRegistrationNotifier(sms ?? fakeSms, mail, settings ?? new StoreOnboardingSettings(), NullLogger<StoreRegistrationNotifier>.Instance), fakeSms, mail);
    }

    [Fact]
    public async Task Approval_sends_sms_and_email_with_the_reference()
    {
        var (notifier, sms, email) = Build();

        await notifier.NotifyDecisionAsync(Registration(StoreRegistrationStatus.Approved));

        var text = Assert.Single(sms.Sent);
        Assert.Equal("9876543210", text.Phone);
        Assert.Contains("SR-ABCD2345", text.Text);
        Assert.Contains("approved", text.Text);
        var mail = Assert.Single(email.Sent);
        Assert.Equal("owner@example.com", mail.To);
        Assert.Contains("approved", mail.Subject);
        Assert.StartsWith("Hello Asha Patil,", mail.Body);
    }

    [Fact]
    public async Task Needs_info_and_rejection_carry_the_admins_note_and_the_link()
    {
        var (notifier, sms, email) = Build(new StoreOnboardingSettings { PublicApplicationUrl = "https://stores.example.com/" });

        await notifier.NotifyDecisionAsync(Registration(StoreRegistrationStatus.NeedsInfo, "PAN photo is unclear"));
        await notifier.NotifyDecisionAsync(Registration(StoreRegistrationStatus.Rejected, "Licence expired"));

        Assert.Contains("PAN photo is unclear", sms.Sent[0].Text);
        Assert.Contains("https://stores.example.com/register-store", sms.Sent[0].Text);
        Assert.Contains("PAN photo is unclear", email.Sent[0].Body);
        Assert.Contains("not approved", sms.Sent[1].Text);
        Assert.Contains("Licence expired", sms.Sent[1].Text);
        Assert.Contains("Licence expired", email.Sent[1].Body);
    }

    [Fact]
    public async Task A_long_note_is_shortened_in_the_sms_but_complete_in_the_email_and_control_characters_are_removed()
    {
        var (notifier, sms, email) = Build();
        var note = "Line one\r\nBcc: attacker@example.com\n" + new string('x', 400);

        await notifier.NotifyDecisionAsync(Registration(StoreRegistrationStatus.Rejected, note));

        Assert.True(sms.Sent[0].Text.Length < 260, sms.Sent[0].Text.Length.ToString());
        Assert.EndsWith("…", sms.Sent[0].Text);
        Assert.DoesNotContain('\n', sms.Sent[0].Text);
        Assert.DoesNotContain("\r", email.Sent[0].Body);
        Assert.DoesNotContain("\nBcc:", email.Sent[0].Body);
        Assert.Contains(new string('x', 400), email.Sent[0].Body);
        Assert.DoesNotContain('\n', email.Sent[0].Subject);
    }

    [Fact]
    public async Task Skips_channels_that_are_unavailable_or_have_no_address()
    {
        var (notifier, sms, email) = Build();
        sms.IsAvailable = false;
        await notifier.NotifyDecisionAsync(Registration(StoreRegistrationStatus.Approved));
        Assert.Empty(sms.Sent);
        Assert.Single(email.Sent);

        sms.IsAvailable = true;
        await notifier.NotifyDecisionAsync(Registration(StoreRegistrationStatus.Approved, email: null));
        Assert.Single(sms.Sent);
        Assert.Single(email.Sent);
    }

    [Fact]
    public async Task A_failing_channel_never_throws_and_does_not_stop_the_other()
    {
        var mail = new CapturingEmail();
        var (notifier, _, _) = Build(sms: new ThrowingSms(), email: mail);
        await notifier.NotifyDecisionAsync(Registration(StoreRegistrationStatus.Approved));
        Assert.Single(mail.Sent);

        var broken = new CapturingEmail { Fail = true };
        var (second, sms, _) = Build(email: broken);
        await second.NotifyDecisionAsync(Registration(StoreRegistrationStatus.Approved));
        Assert.Single(sms.Sent);
    }

    [Theory]
    [InlineData(StoreRegistrationStatus.Draft)]
    [InlineData(StoreRegistrationStatus.Submitted)]
    public async Task Statuses_that_are_not_a_decision_send_nothing(StoreRegistrationStatus status)
    {
        var (notifier, sms, email) = Build();
        await notifier.NotifyDecisionAsync(Registration(status));
        Assert.Empty(sms.Sent);
        Assert.Empty(email.Sent);
    }

    [Theory]
    [InlineData("javascript:alert(1)")]
    [InlineData("https://user:pass@stores.example.com")]
    [InlineData("not a url")]
    public void The_public_url_setting_must_be_a_plain_http_address(string url)
    {
        Assert.Throws<InvalidOperationException>(() => new StoreOnboardingSettings { PublicApplicationUrl = url }.Validate());
        new StoreOnboardingSettings { PublicApplicationUrl = "https://stores.example.com" }.Validate();
        new StoreOnboardingSettings().Validate();
    }
}
