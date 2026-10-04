using System.Security.Cryptography;
using Vitals.Data.Secrets;

namespace Vitals.Data.Tests.Secrets;

public class SecretProtectorTests
{
    private static readonly string K1 = SecretKeyRing.NewKey();
    private static readonly string K2 = SecretKeyRing.NewKey();
    private static readonly Guid RecordId = Guid.CreateVersion7();
    private static readonly Guid ItemId = Guid.CreateVersion7();

    private static SecretProtector Protector(string active, params (string, string?)[] keys) => new(SecretKeyRing.Create(active, keys));

    [Theory]
    [InlineData("Northwind-API-2026!")]
    [InlineData("pässwörd mit Ümlaut ✓")]
    [InlineData("")]
    public void A_value_round_trips(string plaintext)
    {
        var protector = Protector("k1", ("k1", K1));

        var encrypted = protector.Encrypt(plaintext, RecordId, ItemId);

        Assert.Equal(plaintext, protector.Decrypt(encrypted, RecordId, ItemId));
        Assert.Equal(("k1", 12, 16), (encrypted.KeyId, encrypted.Nonce.Length, encrypted.Tag.Length));
    }

    [Fact]
    public void Each_encryption_uses_a_new_nonce()
    {
        var protector = Protector("k1", ("k1", K1));

        var first = protector.Encrypt("same value", RecordId, ItemId);
        var second = protector.Encrypt("same value", RecordId, ItemId);

        Assert.NotEqual(first.Nonce, second.Nonce);
        Assert.NotEqual(first.Ciphertext, second.Ciphertext);
    }

    [Fact]
    public void A_value_only_decrypts_for_the_secret_it_was_written_for()
    {
        var protector = Protector("k1", ("k1", K1));
        var encrypted = protector.Encrypt("svc_harbor_sftp password", RecordId, ItemId);

        Assert.Throws<CryptographicException>(() => protector.Decrypt(encrypted, Guid.CreateVersion7(), ItemId));
        Assert.Throws<CryptographicException>(() => protector.Decrypt(encrypted, RecordId, Guid.CreateVersion7()));
    }

    [Fact]
    public void A_changed_ciphertext_is_detected()
    {
        var protector = Protector("k1", ("k1", K1));
        var encrypted = protector.Encrypt("svc_harbor_sftp password", RecordId, ItemId);
        encrypted.Ciphertext[0] ^= 0xFF;

        var error = Assert.Throws<CryptographicException>(() => protector.Decrypt(encrypted, RecordId, ItemId));

        Assert.Equal("A stored secret value failed its integrity check, so it cannot be read.", error.Message);
    }

    [Fact]
    public void Values_written_with_an_older_key_stay_readable_after_rotation()
    {
        var before = Protector("k1", ("k1", K1)).Encrypt("written before rotation", RecordId, ItemId);
        var rotated = Protector("k2", ("k1", K1), ("k2", K2));

        Assert.Equal("written before rotation", rotated.Decrypt(before, RecordId, ItemId));
        Assert.Equal("k2", rotated.Encrypt("written after", RecordId, ItemId).KeyId);
    }

    [Fact]
    public void A_value_whose_key_is_gone_cannot_be_read_and_the_message_names_the_key()
    {
        var before = Protector("k1", ("k1", K1)).Encrypt("written before rotation", RecordId, ItemId);

        var error = Assert.Throws<InvalidOperationException>(() => Protector("k2", ("k2", K2)).Decrypt(before, RecordId, ItemId));

        Assert.Equal("A secret value was encrypted with the key 'k1', which is not configured (Secrets:Keys:k1).", error.Message);
    }
}
