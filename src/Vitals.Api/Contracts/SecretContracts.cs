using Vitals.Data.Secrets;

namespace Vitals.Api.Contracts;

/// <summary>The value to store for a secret (error key <c>value</c>). Up to 10,000 characters, kept exactly as sent.</summary>
public sealed record SetSecretValueRequest
{
    public required string Value { get; init; }
}

/// <summary>A revealed secret value. Revealing is audited; the response is never cached.</summary>
public sealed record RevealedSecretResponse(string Value)
{
    public static RevealedSecretResponse From(RevealedSecret secret) => new(secret.Value);
}
