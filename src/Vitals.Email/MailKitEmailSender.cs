using System.Net.Sockets;
using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;

namespace Vitals.Email;

/// <summary>
/// Sends email with MailKit (MIT) over SMTP. Each message is plain text plus HTML (<c>multipart/alternative</c>) and says
/// it was sent automatically (<c>Auto-Submitted: auto-generated</c>), so out-of-office replies stay away. Subjects and names
/// are made one line before they become headers, and every address must be exactly one address, so nothing a record
/// holds can add a header or a recipient. The relay's certificate is checked as the operating system checks it; nothing
/// turns that off. Every failure becomes an <see cref="EmailException"/> whose <see cref="EmailProblem"/> says what to
/// check, and never holds the password.
/// </summary>
/// <param name="timeout">How long the relay has to answer each step, the connection included: <see cref="DefaultTimeout"/> unless set.</param>
public sealed class MailKitEmailSender(TimeSpan? timeout = null) : IEmailSender
{
    public static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(30);

    private readonly TimeSpan _timeout = timeout ?? DefaultTimeout;

    public async Task<IEmailConnection> ConnectAsync(SmtpRelay relay, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(relay);
        var client = new SmtpClient { Timeout = (int)_timeout.TotalMilliseconds };
        try
        {
            await client.ConnectAsync(relay.Host, relay.Port, Options(relay.Security), cancellationToken);
            if (!string.IsNullOrEmpty(relay.UserName))
            {
                await client.AuthenticateAsync(relay.UserName, relay.Password ?? string.Empty, cancellationToken);
            }

            return new Connection(client, relay, _timeout);
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            client.Dispose();
            throw new EmailException(Describe(ex, relay, null, _timeout), ex);
        }
    }

    /// <summary>The message as MIME, after checking that each address is one address.</summary>
    internal static MimeMessage ToMime(EmailMessage message)
    {
        ArgumentNullException.ThrowIfNull(message);
        var mime = new MimeMessage();
        mime.From.Add(Mailbox(message.From, EmailProblemKind.Sender));
        mime.To.Add(Mailbox(message.To, EmailProblemKind.Recipient));
        mime.Subject = OneLine(message.Subject);
        mime.Headers.Add("Auto-Submitted", "auto-generated");
        mime.Headers.Add("X-Auto-Response-Suppress", "All");
        mime.Body = new BodyBuilder { TextBody = message.TextBody, HtmlBody = message.HtmlBody }.ToMessageBody();
        return mime;
    }

    /// <summary>Text for a header: control characters (line breaks among them) become spaces, and runs of spaces one.</summary>
    internal static string OneLine(string? text) =>
        string.Join(' ', new string([.. (text ?? string.Empty).Select(c => char.IsControl(c) ? ' ' : c)]).Split(' ', StringSplitOptions.RemoveEmptyEntries));

    private static MailboxAddress Mailbox(EmailAddress address, EmailProblemKind kind)
    {
        var text = address.Address?.Trim() ?? string.Empty;
        if (text.Length == 0 || text.Any(char.IsControl) || !MailboxAddress.TryParse(text, out var parsed)
            || parsed.Route.Count > 0 || !string.IsNullOrEmpty(parsed.Name) || parsed.LocalPart.Length == 0 || parsed.Domain.Length == 0 || !string.Equals(parsed.Address, text, StringComparison.OrdinalIgnoreCase))
        {
            var who = kind == EmailProblemKind.Sender ? "The sender address" : "The recipient address";
            throw new EmailException(new EmailProblem(
                kind,
                $"{who} isn’t one email address",
                kind == EmailProblemKind.Sender ? "Enter the sender address as name@example.org." : "Fix the address where it comes from: the record’s owner email or its support contacts.",
                OneLine(text),
                EndsConnection: false));
        }

        return new MailboxAddress(OneLine(address.Name), text);
    }

    private static SecureSocketOptions Options(SmtpSecurity security) => security switch
    {
        SmtpSecurity.None => SecureSocketOptions.None,
        SmtpSecurity.StartTls => SecureSocketOptions.StartTls,
        _ => SecureSocketOptions.SslOnConnect,
    };

    /// <summary>The failure in plain words. <paramref name="message"/> is the message being sent, when there was one.</summary>
    internal static EmailProblem Describe(Exception ex, SmtpRelay relay, EmailMessage? message, TimeSpan timeout)
    {
        var technical = Technical(ex);
        var reach = $"Couldn’t reach {relay.Host} on port {relay.Port}";
        return ex switch
        {
            EmailException email => email.Problem,
            SocketException { SocketErrorCode: SocketError.HostNotFound or SocketError.NoData or SocketError.TryAgain } => new(
                EmailProblemKind.HostNotFound,
                $"Couldn’t find {relay.Host}",
                "The name doesn’t resolve from this server. Check its spelling, or use the relay’s IP address.",
                technical),
            TimeoutException or OperationCanceledException or SocketException { SocketErrorCode: SocketError.TimedOut } => new(
                EmailProblemKind.Unreachable,
                reach,
                $"Nothing answered within {timeout.TotalSeconds:0} seconds. Check the host name and port, and that this server is allowed through the firewall to the relay.",
                "Connection timed out"),
            SocketException => new(
                EmailProblemKind.Unreachable,
                reach,
                "The connection was refused. Check the port, and that the relay is running and accepts connections from this server.",
                technical),
            SslHandshakeException => new(
                EmailProblemKind.Secure,
                $"Couldn’t make a secure connection to {relay.Host}",
                "The relay’s certificate isn’t trusted by this server, or the port doesn’t expect TLS. Check the security choice and the port.",
                technical),
            NotSupportedException when relay.Security == SmtpSecurity.StartTls && technical.Contains("STARTTLS", StringComparison.OrdinalIgnoreCase) => new(
                EmailProblemKind.Secure,
                $"{relay.Host} doesn’t offer STARTTLS on port {relay.Port}",
                "Choose None for a relay on the same network that only speaks plain text, or TLS if the port expects it from the first byte.",
                technical),
            NotSupportedException when !string.IsNullOrEmpty(relay.UserName) => new(
                EmailProblemKind.SignIn,
                "The relay doesn’t offer sign-in",
                "Leave the user name and password empty if the relay accepts mail from this server without signing in. Some relays offer sign-in only over a secure connection.",
                technical),
            AuthenticationException => new(
                EmailProblemKind.SignIn,
                "The relay refused the sign-in",
                "Check the user name and password, or leave them empty if the relay accepts mail from this server without signing in.",
                technical),
            SmtpCommandException { ErrorCode: SmtpErrorCode.SenderNotAccepted } command => new(
                EmailProblemKind.Sender,
                $"The relay refused the sender address {message?.From.Address}",
                "Use an address the relay accepts mail from, usually one in your organization’s domain.",
                Status(command),
                EndsConnection: false),
            SmtpCommandException { ErrorCode: SmtpErrorCode.RecipientNotAccepted } command => new(
                EmailProblemKind.Recipient,
                $"The relay refused {message?.To.Address}",
                "If the address is wrong, fix it where it comes from: the record’s owner email or its support contacts.",
                Status(command),
                EndsConnection: false),
            SmtpCommandException command => new(
                EmailProblemKind.Other,
                "The relay refused the message",
                "The relay said why below. If it keeps happening, ask whoever runs the relay.",
                Status(command),
                EndsConnection: false),
            _ => new(
                EmailProblemKind.Other,
                $"The connection to {relay.Host} failed",
                "Try again. If it keeps happening, check the relay’s settings with whoever runs it.",
                technical),
        };
    }

    private static string Status(SmtpCommandException command) => Technical(new InvalidOperationException($"{(int)command.StatusCode} {command.Message}"));

    /// <summary>The first line of what was said, at most 300 characters.</summary>
    private static string Technical(Exception ex)
    {
        var line = OneLine(ex.Message.Split('\n')[0]);
        return line.Length <= 300 ? line : line[..300];
    }

    private sealed class Connection(SmtpClient client, SmtpRelay relay, TimeSpan timeout) : IEmailConnection
    {
        public async Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default)
        {
            var mime = ToMime(message);
            try
            {
                await client.SendAsync(mime, cancellationToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
            {
                var problem = Describe(ex, relay, message, timeout);
                throw new EmailException(client.IsConnected ? problem : problem with { EndsConnection = true }, ex);
            }
        }

        public async ValueTask DisposeAsync()
        {
            try
            {
                if (client.IsConnected)
                {
                    using var quit = new CancellationTokenSource(TimeSpan.FromSeconds(5));
                    await client.DisconnectAsync(true, quit.Token);
                }
            }
            catch (Exception ex) when (ex is IOException or SocketException or ProtocolException or OperationCanceledException or ServiceNotConnectedException)
            {
                // Saying goodbye is a courtesy: the messages are already sent or refused.
            }
            finally
            {
                client.Dispose();
            }
        }
    }
}
