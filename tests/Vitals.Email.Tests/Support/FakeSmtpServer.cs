using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Text;
using MimeKit;

namespace Vitals.Email.Tests.Support;

/// <summary>A message the fake relay accepted: who it was from and to on the envelope, and what was sent.</summary>
public sealed record ReceivedMessage(string MailFrom, IReadOnlyList<string> Recipients, string Data)
{
    public MimeMessage Mime => MimeMessage.Load(new MemoryStream(Encoding.UTF8.GetBytes(Data)));
}

/// <summary>
/// A mail relay for tests, on a free port of 127.0.0.1, that speaks just enough SMTP for MailKit: EHLO, AUTH PLAIN (when
/// <see cref="UserName"/> is set), MAIL, RCPT, DATA, RSET, NOOP and QUIT. It never sends anything anywhere: what it
/// accepts is kept in <see cref="Messages"/>. Recipients in <see cref="RefusedRecipients"/> get 550; with
/// <see cref="Silent"/> it accepts connections and never answers. Shared with the API's tests (linked there).
/// </summary>
public sealed class FakeSmtpServer : IAsyncDisposable
{
    private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
    private readonly CancellationTokenSource _stop = new();
    private readonly Task _accepting;

    public FakeSmtpServer()
    {
        _listener.Start();
        Port = ((IPEndPoint)_listener.LocalEndpoint).Port;
        _accepting = AcceptAsync();
    }

    public int Port { get; }

    /// <summary>When set, sign-in is offered (AUTH PLAIN) and required, and only this user name and <see cref="Password"/> pass.</summary>
    public string? UserName { get; set; }

    public string? Password { get; set; }

    /// <summary>Addresses the relay refuses with 550 5.1.1, ignoring case.</summary>
    public ConcurrentDictionary<string, bool> RefusedRecipients { get; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Accepts connections and never says a word.</summary>
    public bool Silent { get; set; }

    public ConcurrentQueue<ReceivedMessage> Messages { get; } = new();

    /// <summary>The user names and passwords sign-ins were tried with, in order.</summary>
    public ConcurrentQueue<(string UserName, string Password)> SignIns { get; } = new();

    public int Connections => _connections;

    private int _connections;

    public async ValueTask DisposeAsync()
    {
        await _stop.CancelAsync();
        _listener.Stop();
        try
        {
            await _accepting;
        }
        catch (Exception ex) when (ex is OperationCanceledException or ObjectDisposedException or SocketException)
        {
        }

        _stop.Dispose();
    }

    private async Task AcceptAsync()
    {
        while (!_stop.IsCancellationRequested)
        {
            TcpClient client;
            try
            {
                client = await _listener.AcceptTcpClientAsync(_stop.Token);
            }
            catch (Exception ex) when (ex is OperationCanceledException or ObjectDisposedException or SocketException)
            {
                return;
            }

            Interlocked.Increment(ref _connections);
            _ = Task.Run(() => ServeAsync(client));
        }
    }

    private async Task ServeAsync(TcpClient client)
    {
        using var _ = client;
        try
        {
            if (Silent)
            {
                await Task.Delay(Timeout.Infinite, _stop.Token);
                return;
            }

            var stream = client.GetStream();
            using var reader = new StreamReader(stream, new UTF8Encoding(false));
            await using var writer = new StreamWriter(stream, new UTF8Encoding(false)) { NewLine = "\r\n", AutoFlush = true };
            await writer.WriteLineAsync("220 fake.relay ESMTP ready");
            var signedIn = UserName is null;
            string? from = null;
            var recipients = new List<string>();
            while (await reader.ReadLineAsync(_stop.Token) is { } line)
            {
                var verb = line.Split(' ')[0].ToUpperInvariant();
                switch (verb)
                {
                    case "EHLO":
                        await writer.WriteLineAsync(UserName is null ? "250-fake.relay\r\n250 8BITMIME" : "250-fake.relay\r\n250-AUTH PLAIN\r\n250 8BITMIME");
                        break;
                    case "HELO":
                        await writer.WriteLineAsync("250 fake.relay");
                        break;
                    case "AUTH":
                        var parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                        var response = parts.Length > 2 ? parts[2] : null;
                        if (response is null)
                        {
                            await writer.WriteLineAsync("334 ");
                            response = await reader.ReadLineAsync(_stop.Token) ?? string.Empty;
                        }

                        var plain = Encoding.UTF8.GetString(Convert.FromBase64String(response)).Split('\0');
                        SignIns.Enqueue((plain[1], plain[2]));
                        signedIn = plain[1] == UserName && plain[2] == Password;
                        await writer.WriteLineAsync(signedIn ? "235 2.7.0 Authentication successful" : "535 5.7.8 Authentication credentials invalid");
                        break;
                    case "MAIL":
                        if (!signedIn)
                        {
                            await writer.WriteLineAsync("530 5.7.0 Authentication required");
                            break;
                        }

                        from = Address(line);
                        recipients.Clear();
                        await writer.WriteLineAsync("250 2.1.0 Sender OK");
                        break;
                    case "RCPT":
                        var to = Address(line);
                        if (RefusedRecipients.ContainsKey(to))
                        {
                            await writer.WriteLineAsync("550 5.1.1 No such mailbox");
                            break;
                        }

                        recipients.Add(to);
                        await writer.WriteLineAsync("250 2.1.5 Recipient OK");
                        break;
                    case "DATA":
                        await writer.WriteLineAsync("354 Send the message, end with <CRLF>.<CRLF>");
                        var data = new StringBuilder();
                        while (await reader.ReadLineAsync(_stop.Token) is { } dataLine && dataLine != ".")
                        {
                            data.Append(dataLine.StartsWith("..", StringComparison.Ordinal) ? dataLine[1..] : dataLine).Append("\r\n");
                        }

                        Messages.Enqueue(new ReceivedMessage(from ?? string.Empty, [.. recipients], data.ToString()));
                        recipients.Clear();
                        await writer.WriteLineAsync("250 2.0.0 Queued");
                        break;
                    case "RSET":
                        from = null;
                        recipients.Clear();
                        await writer.WriteLineAsync("250 2.0.0 OK");
                        break;
                    case "NOOP":
                        await writer.WriteLineAsync("250 2.0.0 OK");
                        break;
                    case "QUIT":
                        await writer.WriteLineAsync("221 2.0.0 Bye");
                        return;
                    default:
                        await writer.WriteLineAsync("502 5.5.2 Command not recognized");
                        break;
                }
            }
        }
        catch (Exception ex) when (ex is IOException or OperationCanceledException or ObjectDisposedException or SocketException)
        {
            // The client went, or the test is over.
        }
    }

    /// <summary>The address between the angle brackets of a MAIL FROM or RCPT TO line.</summary>
    private static string Address(string line)
    {
        var start = line.IndexOf('<', StringComparison.Ordinal);
        var end = line.IndexOf('>', start + 1);
        return start >= 0 && end > start ? line[(start + 1)..end] : string.Empty;
    }
}
