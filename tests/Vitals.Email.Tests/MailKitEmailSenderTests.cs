using System.Net;
using System.Net.Sockets;
using Vitals.Email.Tests.Support;

namespace Vitals.Email.Tests;

/// <summary>The MailKit sender against a fake relay on this machine: nothing is ever sent anywhere else.</summary>
public sealed class MailKitEmailSenderTests : IAsyncDisposable
{
    private static readonly EmailAddress Sender = new("vitals@riverton.example", "VITALS");

    private readonly FakeSmtpServer _relay = new();
    private readonly MailKitEmailSender _sender = new(TimeSpan.FromSeconds(2));

    public ValueTask DisposeAsync() => _relay.DisposeAsync();

    private SmtpRelay Relay(string? userName = null, string? password = null) => new("127.0.0.1", _relay.Port, SmtpSecurity.None, userName, password);

    private static EmailMessage Message(string to, string subject = "VITALS: 1 thing needs attention on Harbor HR", string? name = "Marcus Lee") =>
        new(Sender, new EmailAddress(to, name), subject, "Hello Marcus,\n\nThe text part.", "<p>Hello Marcus,</p><p>The HTML part.</p>");

    private static int FreePort()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        return port;
    }

    [Fact]
    public async Task A_message_goes_as_plain_text_and_html_to_one_recipient_marked_as_automatic()
    {
        await using (var connection = await _sender.ConnectAsync(Relay()))
        {
            await connection.SendAsync(Message("marcus.lee@riverton.example"));
        }

        var received = Assert.Single(_relay.Messages);
        Assert.Equal("vitals@riverton.example", received.MailFrom);
        Assert.Equal(["marcus.lee@riverton.example"], received.Recipients);
        var mime = received.Mime;
        Assert.Equal("VITALS: 1 thing needs attention on Harbor HR", mime.Subject);
        Assert.Equal("\"VITALS\" <vitals@riverton.example>", mime.From.ToString());
        Assert.Equal("\"Marcus Lee\" <marcus.lee@riverton.example>", mime.To.ToString());
        Assert.Equal("auto-generated", mime.Headers["Auto-Submitted"]);
        Assert.Equal("multipart/alternative", mime.Body!.ContentType.MimeType);
        Assert.Contains("The text part.", mime.TextBody, StringComparison.Ordinal);
        Assert.Contains("<p>The HTML part.</p>", mime.HtmlBody, StringComparison.Ordinal);
    }

    [Fact]
    public async Task One_connection_sends_several_messages()
    {
        await using (var connection = await _sender.ConnectAsync(Relay()))
        {
            await connection.SendAsync(Message("marcus.lee@riverton.example"));
            await connection.SendAsync(Message("dana.whitfield@riverton.example", name: "Dana Whitfield"));
        }

        Assert.Equal(["marcus.lee@riverton.example", "dana.whitfield@riverton.example"], _relay.Messages.Select(m => m.Recipients.Single()));
        Assert.Equal(1, _relay.Connections);
    }

    [Fact]
    public async Task It_signs_in_with_the_user_name_and_password()
    {
        (_relay.UserName, _relay.Password) = ("svc-vitals-mail", "relay-pass-1");

        await using (var connection = await _sender.ConnectAsync(Relay("svc-vitals-mail", "relay-pass-1")))
        {
            await connection.SendAsync(Message("marcus.lee@riverton.example"));
        }

        Assert.Equal(("svc-vitals-mail", "relay-pass-1"), Assert.Single(_relay.SignIns));
        Assert.Single(_relay.Messages);
    }

    [Fact]
    public async Task A_refused_sign_in_says_so_without_the_password()
    {
        (_relay.UserName, _relay.Password) = ("svc-vitals-mail", "relay-pass-1");

        var problem = (await Assert.ThrowsAsync<EmailException>(() => _sender.ConnectAsync(Relay("svc-vitals-mail", "wrong-pass-9")))).Problem;

        Assert.Equal((EmailProblemKind.SignIn, "The relay refused the sign-in"), (problem.Kind, problem.Title));
        Assert.Contains("535", problem.Technical, StringComparison.Ordinal);
        Assert.DoesNotContain("wrong-pass-9", problem.Title + problem.Advice + problem.Technical + problem.Line, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_user_name_for_a_relay_without_sign_in_says_so()
    {
        var problem = (await Assert.ThrowsAsync<EmailException>(() => _sender.ConnectAsync(Relay("svc-vitals-mail", "relay-pass-1")))).Problem;

        Assert.Equal((EmailProblemKind.SignIn, "The relay doesn’t offer sign-in"), (problem.Kind, problem.Title));
    }

    [Fact]
    public async Task A_port_nobody_listens_on_cant_be_reached()
    {
        var port = FreePort();

        var problem = (await Assert.ThrowsAsync<EmailException>(() => _sender.ConnectAsync(new SmtpRelay("127.0.0.1", port, SmtpSecurity.None)))).Problem;

        Assert.Equal((EmailProblemKind.Unreachable, $"Couldn’t reach 127.0.0.1 on port {port}"), (problem.Kind, problem.Title));
    }

    [Fact]
    public async Task A_relay_that_never_answers_times_out()
    {
        _relay.Silent = true;

        var problem = (await Assert.ThrowsAsync<EmailException>(() => _sender.ConnectAsync(Relay()))).Problem;

        Assert.Equal((EmailProblemKind.Unreachable, "Connection timed out"), (problem.Kind, problem.Technical));
        Assert.StartsWith("Nothing answered within 2 seconds.", problem.Advice, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_name_that_doesnt_resolve_is_not_found()
    {
        var problem = (await Assert.ThrowsAsync<EmailException>(() => _sender.ConnectAsync(new SmtpRelay("relay.vitals-test.invalid", 25, SmtpSecurity.None)))).Problem;

        Assert.Equal((EmailProblemKind.HostNotFound, "Couldn’t find relay.vitals-test.invalid"), (problem.Kind, problem.Title));
    }

    [Fact]
    public async Task Starttls_from_a_relay_that_doesnt_offer_it_says_so()
    {
        var problem = (await Assert.ThrowsAsync<EmailException>(() => _sender.ConnectAsync(Relay() with { Security = SmtpSecurity.StartTls }))).Problem;

        Assert.Equal((EmailProblemKind.Secure, $"127.0.0.1 doesn’t offer STARTTLS on port {_relay.Port}"), (problem.Kind, problem.Title));
    }

    [Fact]
    public async Task A_refused_recipient_fails_that_message_only()
    {
        _relay.RefusedRecipients["fleet@riverton.example"] = true;

        await using (var connection = await _sender.ConnectAsync(Relay()))
        {
            var problem = (await Assert.ThrowsAsync<EmailException>(() => connection.SendAsync(Message("fleet@riverton.example")))).Problem;
            Assert.Equal((EmailProblemKind.Recipient, "The relay refused fleet@riverton.example", "550 5.1.1 No such mailbox", false), (problem.Kind, problem.Title, problem.Technical, problem.EndsConnection));
            Assert.Equal("The relay refused fleet@riverton.example: 550 5.1.1 No such mailbox", problem.Line);

            await connection.SendAsync(Message("rob.tanaka@riverton.example"));
        }

        Assert.Equal("rob.tanaka@riverton.example", Assert.Single(_relay.Messages).Recipients.Single());
    }

    [Fact]
    public async Task Line_breaks_in_a_subject_or_a_name_never_make_headers_or_recipients()
    {
        await using (var connection = await _sender.ConnectAsync(Relay()))
        {
            await connection.SendAsync(Message("marcus.lee@riverton.example", "Harbor HR\r\nBcc: evil@attacker.example", "Marcus\r\nCc: evil@attacker.example"));
        }

        var received = Assert.Single(_relay.Messages);
        Assert.Equal(["marcus.lee@riverton.example"], received.Recipients);
        Assert.DoesNotContain(received.Data.Split("\r\n"), line => line.StartsWith("Bcc:", StringComparison.OrdinalIgnoreCase) || line.StartsWith("Cc:", StringComparison.OrdinalIgnoreCase));
        Assert.Equal("Harbor HR Bcc: evil@attacker.example", received.Mime.Subject);
        Assert.Empty(received.Mime.Cc);
        Assert.Empty(received.Mime.Bcc);
    }

    [Theory]
    [InlineData("marcus")]
    [InlineData("marcus@riverton.example, evil@attacker.example")]
    [InlineData("Marcus <marcus@riverton.example>")]
    [InlineData("marcus@riverton.example\r\nBcc: evil@attacker.example")]
    public async Task An_address_that_isnt_one_address_is_refused_before_anything_goes(string address)
    {
        await using (var connection = await _sender.ConnectAsync(Relay()))
        {
            var problem = (await Assert.ThrowsAsync<EmailException>(() => connection.SendAsync(Message(address)))).Problem;
            Assert.Equal((EmailProblemKind.Recipient, "The recipient address isn’t one email address", false), (problem.Kind, problem.Title, problem.EndsConnection));
        }

        Assert.Empty(_relay.Messages);
    }

    [Fact]
    public void A_relay_never_shows_its_password_as_text_or_json()
    {
        var relay = new SmtpRelay("smtp-relay.corp.riverton.example", 587, SmtpSecurity.StartTls, "svc-vitals-mail", "relay-pass-1");

        Assert.Equal("smtp-relay.corp.riverton.example:587 (StartTls, as svc-vitals-mail)", relay.ToString());
        Assert.DoesNotContain("relay-pass-1", System.Text.Json.JsonSerializer.Serialize(relay), StringComparison.Ordinal);
        Assert.Equal("smtp-relay.corp.riverton.example:25 (None)", new SmtpRelay("smtp-relay.corp.riverton.example", 25, SmtpSecurity.None).ToString());
    }
}
