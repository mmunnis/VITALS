using System.Linq.Expressions;
using Vitals.Data.Entities;

namespace Vitals.Data.Audit;

/// <summary>
/// Which audit events are sign-in activity (the audit history spec, 3.3 and 3.4): sign-ins, sign-outs, wrong
/// passwords, lockouts and refused sign-ins. They are removed once older than "Keep sign-in activity for"; everything
/// else in the log is a change, kept for good (the daily clean-up's own event too).
/// </summary>
public static class AuditActions
{
    /// <summary>The sign-in activity actions, in the order the Audit log's Action filter lists them.</summary>
    public static IReadOnlyList<AuditAction> SignInActivity { get; } =
        [AuditAction.SignIn, AuditAction.SignOut, AuditAction.WrongPassword, AuditAction.Lockout, AuditAction.SignInRefused];

    /// <summary>An event that is sign-in activity, as a query can use it.</summary>
    public static Expression<Func<AuditEventEntity, bool>> IsSignInActivity { get; } = e =>
        e.Action == AuditAction.SignIn || e.Action == AuditAction.SignOut || e.Action == AuditAction.WrongPassword
        || e.Action == AuditAction.Lockout || e.Action == AuditAction.SignInRefused;

    /// <summary>An event that is a change: anything but sign-in activity.</summary>
    public static Expression<Func<AuditEventEntity, bool>> IsChange { get; } = e =>
        e.Action != AuditAction.SignIn && e.Action != AuditAction.SignOut && e.Action != AuditAction.WrongPassword
        && e.Action != AuditAction.Lockout && e.Action != AuditAction.SignInRefused;

    public static bool IsSignInAction(AuditAction action) =>
        action is AuditAction.SignIn or AuditAction.SignOut or AuditAction.WrongPassword or AuditAction.Lockout or AuditAction.SignInRefused;
}
