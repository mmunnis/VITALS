using System.Diagnostics.CodeAnalysis;
using Vitals.Core.Fields;

namespace Vitals.Data;

public enum OperationStatus
{
    Ok,
    Invalid,
    NotFound,
    Conflict,
}

/// <summary>
/// The outcome of a domain operation. Expected outcomes are results, not exceptions.
/// Phase 3 maps Ok, Invalid, NotFound and Conflict to 200, 400, 404 and 409.
/// </summary>
public sealed class OperationResult<T>
    where T : notnull
{
    private OperationResult(OperationStatus status, T? value, IReadOnlyList<FieldError> errors, string? message, Guid? currentStamp = null, long? currentVersion = null)
    {
        Status = status;
        Value = value;
        Errors = errors;
        Message = message;
        CurrentStamp = currentStamp;
        CurrentVersion = currentVersion;
    }

    public OperationStatus Status { get; }

    /// <summary>Set only when the status is Ok.</summary>
    public T? Value { get; }

    /// <summary>Path-keyed errors (for example <c>values.environments[id].ips[1]</c>); set only when the status is Invalid.</summary>
    public IReadOnlyList<FieldError> Errors { get; }

    /// <summary>A sentence for the user, for NotFound and Conflict (and optionally Invalid).</summary>
    public string? Message { get; }

    /// <summary>
    /// Set only on a Conflict caused by a stale <c>ConcurrencyStamp</c>: the stamp the record (or knowledge entry) has now.
    /// Phase 3 returns it in the 409 ProblemDetails (spec section 5).
    /// </summary>
    public Guid? CurrentStamp { get; }

    /// <summary>
    /// Set only on a Conflict caused by a stale version (a lookup category, the settings, a template): the version stored
    /// now, which the client should reload to. A Conflict for any other reason leaves it null.
    /// </summary>
    public long? CurrentVersion { get; }

    [MemberNotNullWhen(true, nameof(Value))]
    public bool IsOk => Status == OperationStatus.Ok;

    public static OperationResult<T> Ok(T value) => new(OperationStatus.Ok, value, [], null);

    public static OperationResult<T> Invalid(IReadOnlyList<FieldError> errors, string? message = null)
    {
        if (errors.Count == 0)
        {
            throw new ArgumentException("An invalid result needs at least one error.", nameof(errors));
        }

        return new(OperationStatus.Invalid, default, errors, message);
    }

    public static OperationResult<T> Invalid(string path, string message) => Invalid([new FieldError(path, message)]);

    public static OperationResult<T> NotFound(string message) => new(OperationStatus.NotFound, default, [], message);

    public static OperationResult<T> Conflict(string message) => new(OperationStatus.Conflict, default, [], message);

    /// <summary>The stamp the record has now; the caller's copy is out of date.</summary>
    public static OperationResult<T> Conflict(string message, Guid currentStamp) => new(OperationStatus.Conflict, default, [], message, currentStamp);

    /// <summary>The version stored now; the caller's copy is out of date.</summary>
    public static OperationResult<T> Conflict(string message, long currentVersion) => new(OperationStatus.Conflict, default, [], message, currentVersion: currentVersion);
}
