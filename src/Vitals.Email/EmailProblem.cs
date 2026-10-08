namespace Vitals.Email;

/// <summary>What went wrong sending email, as a person can act on it.</summary>
public enum EmailProblemKind
{
    /// <summary>The relay's name doesn't resolve.</summary>
    HostNotFound,

    /// <summary>Nothing answered on the host and port, or the connection was refused or dropped.</summary>
    Unreachable,

    /// <summary>The secure connection couldn't be made (STARTTLS not offered, a certificate not trusted).</summary>
    Secure,

    /// <summary>The relay refused the user name and password, or offers no sign-in.</summary>
    SignIn,

    /// <summary>The relay refused the sender's address.</summary>
    Sender,

    /// <summary>The relay refused the recipient's address.</summary>
    Recipient,

    /// <summary>Anything else the relay or the connection said no to.</summary>
    Other,
}

/// <summary>
/// A failure to send, in plain words: <see cref="Title"/> says what happened, <see cref="Advice"/> what to check, and
/// <see cref="Technical"/> what the relay or the network said (never a password). <see cref="Line"/> is the one line the
/// reminders log shows. <see cref="EndsConnection"/> is false when only this message failed and the connection can send
/// the next one.
/// </summary>
public sealed record EmailProblem(EmailProblemKind Kind, string Title, string Advice, string Technical, bool EndsConnection = true)
{
    public string Line => $"{Title}: {Technical}";
}

/// <summary>Sending failed; <see cref="Problem"/> says why.</summary>
public sealed class EmailException(EmailProblem problem, Exception? inner = null) : Exception(problem.Line, inner)
{
    public EmailProblem Problem { get; } = problem;
}
