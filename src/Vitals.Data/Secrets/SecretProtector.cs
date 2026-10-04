using System.Security.Cryptography;
using System.Text;

namespace Vitals.Data.Secrets;

/// <summary>An encrypted secret value, as stored in <c>SecretValues</c>.</summary>
public sealed record EncryptedSecret(byte[] Ciphertext, byte[] Nonce, byte[] Tag, string KeyId);

/// <summary>
/// AES-256-GCM for secret values (spec 4.7). Every encryption uses a new random 12-byte nonce and the active key.
/// The record id and the secret's item id are authenticated with the value, so a stored value only decrypts for the
/// secret it was written for (its field key may change: an upgrade can move a secret to a renamed field).
/// </summary>
public sealed class SecretProtector(SecretKeyRing keys)
{
    public const int NonceBytes = 12;
    public const int TagBytes = 16;

    public EncryptedSecret Encrypt(string plaintext, Guid recordId, Guid itemId)
    {
        ArgumentNullException.ThrowIfNull(plaintext);
        var nonce = RandomNumberGenerator.GetBytes(NonceBytes);
        var plain = Encoding.UTF8.GetBytes(plaintext);
        var ciphertext = new byte[plain.Length];
        var tag = new byte[TagBytes];
        try
        {
            using var aes = new AesGcm(keys.Key(keys.ActiveKeyId), TagBytes);
            aes.Encrypt(nonce, plain, ciphertext, tag, AssociatedData(recordId, itemId));
        }
        finally
        {
            CryptographicOperations.ZeroMemory(plain);
        }

        return new EncryptedSecret(ciphertext, nonce, tag, keys.ActiveKeyId);
    }

    /// <summary>
    /// The plaintext. Throws <see cref="InvalidOperationException"/> when the value's key is not configured, and
    /// <see cref="CryptographicException"/> when the stored bytes fail their integrity check (changed in the database,
    /// or copied from another secret).
    /// </summary>
    public string Decrypt(EncryptedSecret secret, Guid recordId, Guid itemId)
    {
        ArgumentNullException.ThrowIfNull(secret);
        var plain = new byte[secret.Ciphertext.Length];
        try
        {
            using var aes = new AesGcm(keys.Key(secret.KeyId), TagBytes);
            aes.Decrypt(secret.Nonce, secret.Ciphertext, secret.Tag, plain, AssociatedData(recordId, itemId));
            return Encoding.UTF8.GetString(plain);
        }
        catch (AuthenticationTagMismatchException)
        {
            throw new CryptographicException("A stored secret value failed its integrity check, so it cannot be read.");
        }
        finally
        {
            CryptographicOperations.ZeroMemory(plain);
        }
    }

    private static byte[] AssociatedData(Guid recordId, Guid itemId) => Encoding.ASCII.GetBytes($"vitals-secret-v1:{recordId:N}:{itemId:N}");
}
