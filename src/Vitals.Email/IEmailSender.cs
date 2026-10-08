namespace Vitals.Email;

/// <summary>
/// Sends email through a relay (sub-project 5 spec 3 "5b"): <see cref="MailKitEmailSender"/> in the app, a test double in
/// tests. A connection sends any number of messages, one at a time.
/// </summary>
public interface IEmailSender
{
    /// <summary>Connects to the relay and signs in when it has a user name. Throws <see cref="EmailException"/>.</summary>
    Task<IEmailConnection> ConnectAsync(SmtpRelay relay, CancellationToken cancellationToken = default);
}

/// <summary>An open connection to the relay. Disposing it says goodbye to the relay.</summary>
public interface IEmailConnection : IAsyncDisposable
{
    /// <summary>
    /// Sends one message. Throws <see cref="EmailException"/>; when its problem doesn't end the connection (the relay
    /// refused this recipient), the next message can still go.
    /// </summary>
    Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default);
}
