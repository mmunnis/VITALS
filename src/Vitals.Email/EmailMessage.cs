using System.Text.Json.Serialization;

namespace Vitals.Email;

/// <summary>How VITALS talks to the mail relay: plain text, plain then STARTTLS, or TLS from the first byte.</summary>
public enum SmtpSecurity
{
    /// <summary>Plain text, for a relay on the same network (usually port 25).</summary>
    None,

    /// <summary>Starts plain and switches to TLS (usually port 587). The relay must offer STARTTLS.</summary>
    StartTls,

    /// <summary>TLS from the first byte (usually port 465).</summary>
    Tls,
}

/// <summary>
/// The mail relay VITALS hands its email to. <see cref="UserName"/> and <see cref="Password"/> are optional: a relay that
/// accepts mail from the server without signing in needs neither. The password never appears in <see cref="ToString"/>
/// or in JSON.
/// </summary>
public sealed record SmtpRelay(string Host, int Port, SmtpSecurity Security, string? UserName = null, [property: JsonIgnore] string? Password = null)
{
    /// <summary>The host, the port and the security, never the password: what a log line may say.</summary>
    public override string ToString() => $"{Host}:{Port} ({Security}{(string.IsNullOrEmpty(UserName) ? string.Empty : $", as {UserName}")})";
}

/// <summary>An address and, optionally, the name shown with it.</summary>
public sealed record EmailAddress(string Address, string? Name = null);

/// <summary>One message: a plain-text part and an HTML part with the same words (sub-project 5 spec 3 "5b").</summary>
public sealed record EmailMessage(EmailAddress From, EmailAddress To, string Subject, string TextBody, string HtmlBody);
