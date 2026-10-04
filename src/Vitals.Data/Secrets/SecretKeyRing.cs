using System.Security.Cryptography;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Configuration;
using Vitals.Data.Entities;

namespace Vitals.Data.Secrets;

/// <summary>
/// The AES-256 keys that secret values are encrypted with (spec 4.7), from configuration:
/// <c>Secrets:Keys:{keyId}</c> holds each key (32 bytes, base64) and <c>Secrets:ActiveKeyId</c> names the one new
/// values are encrypted with. Keys come from environment variables or user-secrets and are never committed. Every
/// stored value records its key id, so a key is rotated by adding a new key and making it the active one: values
/// written before stay readable as long as their key is configured. A blank key is ignored, so an environment variable
/// can switch an old key off. Messages name settings, never key material.
/// </summary>
public sealed partial class SecretKeyRing
{
    public const string ActiveKeyIdKey = "Secrets:ActiveKeyId";
    public const string KeysSection = "Secrets:Keys";
    public const int KeyBytes = 32;

    public const string NotConfiguredMessage =
        "No secret key is configured. Set Secrets:ActiveKeyId and Secrets:Keys:<keyId> (a base64-encoded 32-byte key) in "
        + "environment variables or user-secrets, for example Secrets__ActiveKeyId=k1 and Secrets__Keys__k1=<key>. "
        + "Development creates one on its first run.";

    private readonly Dictionary<string, byte[]> _keys;

    private SecretKeyRing(string activeKeyId, Dictionary<string, byte[]> keys)
    {
        ActiveKeyId = activeKeyId;
        _keys = keys;
    }

    /// <summary>The key new values are encrypted with.</summary>
    public string ActiveKeyId { get; }

    public IReadOnlyCollection<string> KeyIds => _keys.Keys;

    /// <summary>True when any secret key setting is present (Development creates a key only when none is).</summary>
    public static bool IsConfigured(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        return !string.IsNullOrWhiteSpace(configuration[ActiveKeyIdKey])
            || configuration.GetSection(KeysSection).GetChildren().Any(key => !string.IsNullOrWhiteSpace(key.Value));
    }

    /// <summary>Reads and checks the keys. Throws <see cref="InvalidOperationException"/> with a message that says what to fix.</summary>
    public static SecretKeyRing FromConfiguration(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        return Create(
            configuration[ActiveKeyIdKey],
            configuration.GetSection(KeysSection).GetChildren().Select(key => (key.Key, key.Value)));
    }

    /// <summary>Checks the keys given as base64 text, as <see cref="FromConfiguration"/> does.</summary>
    public static SecretKeyRing Create(string? activeKeyId, IEnumerable<(string KeyId, string? Base64Key)> keys)
    {
        ArgumentNullException.ThrowIfNull(keys);
        var ring = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
        foreach (var (keyId, base64) in keys)
        {
            if (string.IsNullOrWhiteSpace(base64))
            {
                continue;
            }

            if (!KeyIdPattern().IsMatch(keyId))
            {
                throw new InvalidOperationException(
                    $"'{keyId}' is not a valid secret key id. Use up to {ColumnLengths.SecretKeyId} letters, digits, dots, dashes or underscores.");
            }

            ring[keyId] = Decode(keyId, base64.Trim());
        }

        var active = activeKeyId?.Trim();
        if (string.IsNullOrEmpty(active))
        {
            throw new InvalidOperationException(ring.Count == 0
                ? NotConfiguredMessage
                : $"{ActiveKeyIdKey} is not set. Set it to the id of one of the keys under {KeysSection}.");
        }

        if (!ring.ContainsKey(active))
        {
            throw new InvalidOperationException($"{ActiveKeyIdKey} does not match any key under {KeysSection}. Set it to the id of one of them.");
        }

        return new SecretKeyRing(active, ring);
    }

    /// <summary>A new random key, as base64 text.</summary>
    public static string NewKey() => Convert.ToBase64String(RandomNumberGenerator.GetBytes(KeyBytes));

    public bool Has(string keyId) => _keys.ContainsKey(keyId);

    /// <summary>The key with id <paramref name="keyId"/>. A value whose key is not configured cannot be read.</summary>
    internal byte[] Key(string keyId) => _keys.TryGetValue(keyId, out var key)
        ? key
        : throw new InvalidOperationException($"A secret value was encrypted with the key '{keyId}', which is not configured ({KeysSection}:{keyId}).");

    private static byte[] Decode(string keyId, string base64)
    {
        var buffer = new byte[KeyBytes + 1];
        try
        {
            if (!Convert.TryFromBase64String(base64, buffer, out var length) || length != KeyBytes)
            {
                throw new InvalidOperationException($"{KeysSection}:{keyId} must be a base64-encoded {KeyBytes}-byte (256-bit) key.");
            }

            return buffer[..KeyBytes];
        }
        finally
        {
            CryptographicOperations.ZeroMemory(buffer);
        }
    }

    [GeneratedRegex(@"^[A-Za-z0-9._-]{1,64}\z")]
    private static partial Regex KeyIdPattern();
}
