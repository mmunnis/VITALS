using System.Collections.Concurrent;
using Vitals.Email;

namespace Vitals.Data.Tests.Support;

/// <summary>
/// A sender that keeps what it is given and never sends anything: addresses in <see cref="Refused"/> are refused (that
/// message only), <see cref="Down"/> makes every connection fail, and <see cref="BeforeConnect"/> and
/// <see cref="AfterSend"/> run before each connection and after each message (a test holds the run there for good, as a
/// server that stops would).
/// </summary>
internal sealed class FakeEmailSender : IEmailSender
{
    public ConcurrentQueue<EmailMessage> Sent { get; } = new();

    public HashSet<string> Refused { get; } = new(StringComparer.OrdinalIgnoreCase);

    public EmailProblem? Down { get; set; }

    public Func<Task>? BeforeConnect { get; set; }

    public Func<EmailMessage, Task>? AfterSend { get; set; }

    /// <summary>A task that never ends: what a server that stopped never comes back from.</summary>
    public static Task Forever() => new TaskCompletionSource().Task;

    public List<SmtpRelay> Relays { get; } = [];

    public async Task<IEmailConnection> ConnectAsync(SmtpRelay relay, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (BeforeConnect is { } before)
        {
            await before();
        }

        Relays.Add(relay);
        if (Down is { } problem)
        {
            throw new EmailException(problem);
        }

        return new Connection(this);
    }

    public static EmailProblem Unreachable(string host = "relay.riverton.example") =>
        new(EmailProblemKind.Unreachable, $"Couldn’t reach {host} on port 25", "Nothing answered within 30 seconds.", "Connection timed out");

    private sealed class Connection(FakeEmailSender sender) : IEmailConnection
    {
        public async Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (sender.Refused.Contains(message.To.Address))
            {
                throw new EmailException(new EmailProblem(EmailProblemKind.Recipient, $"The relay refused {message.To.Address}", "Fix the address.", "550 5.1.1 No such mailbox", EndsConnection: false));
            }

            sender.Sent.Enqueue(message);
            if (sender.AfterSend is { } after)
            {
                await after(message);
            }
        }

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
