using System.Security.Cryptography;
using Microsoft.AspNetCore.Identity;
using Vitals.Data.Entities;

namespace Vitals.Api.Auth;

/// <summary>
/// Signing in with a name that does not exist still verifies the password, against a hash made once at startup by
/// the same hasher. Without it a wrong name answers much faster than a wrong password, which tells an attacker which
/// names exist.
/// </summary>
public sealed class DummyPasswordCheck
{
    private readonly string _hash;

    public DummyPasswordCheck(IPasswordHasher<VitalsUser> hasher)
    {
        ArgumentNullException.ThrowIfNull(hasher);
        _hash = hasher.HashPassword(new VitalsUser("dummy"), Convert.ToBase64String(RandomNumberGenerator.GetBytes(24)));
    }

    /// <summary>Spends the time of a password check. The result is meaningless and ignored.</summary>
    public void Verify(IPasswordHasher<VitalsUser> hasher, string password)
    {
        ArgumentNullException.ThrowIfNull(hasher);
        _ = hasher.VerifyHashedPassword(new VitalsUser("dummy"), _hash, password);
    }
}
