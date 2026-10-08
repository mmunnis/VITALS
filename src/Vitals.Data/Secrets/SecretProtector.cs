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

    private const string IntegrityMessage = "A stored secret value failed its integrity check, so it cannot be read.";

    /// <summary>Secret values are text stored as UTF-8. A strict encoder refuses what UTF-8 cannot hold (a lone surrogate), instead of storing a replacement character.</summary>
    private static readonly UTF8Encoding Utf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    /// <summary>False when <paramref name="text"/> has characters that UTF-8 cannot store (an unpaired surrogate).</summary>
    public static bool CanEncode(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        try
        {
            Utf8.GetByteCount(text);
            return true;
        }
        catch (EncoderFallbackException)
        {
            return false;
        }
    }

    public EncryptedSecret Encrypt(string plaintext, Guid recordId, Guid itemId) => Encrypt(plaintext, AssociatedData(recordId, itemId));

    /// <summary>
    /// The plaintext. Throws <see cref="InvalidOperationException"/> when the value's key is not configured, and
    /// <see cref="CryptographicException"/> when the stored bytes fail their integrity check (changed in the database,
    /// or copied from another secret).
    /// </summary>
    public string Decrypt(EncryptedSecret secret, Guid recordId, Guid itemId) => Decrypt(secret, AssociatedData(recordId, itemId));

    /// <summary>
    /// Encrypts a setting that must never be stored as it is (the mail relay's password, sub-project 5), bound to its
    /// setting's key: it decrypts only as that setting, never as a secret value or another setting.
    /// </summary>
    public EncryptedSecret EncryptSetting(string plaintext, string settingKey) => Encrypt(plaintext, SettingData(settingKey));

    /// <summary>A setting encrypted by <see cref="EncryptSetting"/>, failing as <see cref="Decrypt(EncryptedSecret, Guid, Guid)"/> does.</summary>
    public string DecryptSetting(EncryptedSecret secret, string settingKey) => Decrypt(secret, SettingData(settingKey));

    private EncryptedSecret Encrypt(string plaintext, byte[] associatedData)
    {
        ArgumentNullException.ThrowIfNull(plaintext);
        var nonce = RandomNumberGenerator.GetBytes(NonceBytes);
        var plain = Utf8.GetBytes(plaintext);
        var ciphertext = new byte[plain.Length];
        var tag = new byte[TagBytes];
        try
        {
            using var aes = new AesGcm(keys.Key(keys.ActiveKeyId), TagBytes);
            aes.Encrypt(nonce, plain, ciphertext, tag, associatedData);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(plain);
        }

        return new EncryptedSecret(ciphertext, nonce, tag, keys.ActiveKeyId);
    }

    private string Decrypt(EncryptedSecret secret, byte[] associatedData)
    {
        ArgumentNullException.ThrowIfNull(secret);
        if (secret.Nonce.Length != NonceBytes || secret.Tag.Length != TagBytes)
        {
            // Not what Encrypt writes, so the stored bytes were changed: the same failure as a failed integrity check.
            throw new CryptographicException(IntegrityMessage);
        }

        var plain = new byte[secret.Ciphertext.Length];
        try
        {
            using var aes = new AesGcm(keys.Key(secret.KeyId), TagBytes);
            aes.Decrypt(secret.Nonce, secret.Ciphertext, secret.Tag, plain, associatedData);
            return Encoding.UTF8.GetString(plain);
        }
        catch (AuthenticationTagMismatchException)
        {
            throw new CryptographicException(IntegrityMessage);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(plain);
        }
    }

    private static byte[] AssociatedData(Guid recordId, Guid itemId) => Encoding.ASCII.GetBytes($"vitals-secret-v1:{recordId:N}:{itemId:N}");

    private static byte[] SettingData(string settingKey) => Encoding.UTF8.GetBytes($"vitals-setting-v1:{settingKey}");
}
