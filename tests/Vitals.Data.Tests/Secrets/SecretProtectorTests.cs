using System.Security.Cryptography;
using System.Text;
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

    [Fact]
    public void A_fixed_vector_decrypts_to_its_known_plaintext()
    {
        // Generated once with this code. If this fails, the associated data or the text encoding changed, and every stored value would stop decrypting.
        var protector = Protector("kat-2026", ("kat-2026", "AwoRGB8mLTQ7QklQV15lbHN6gYiPlp2kq7K5wMfO1dw="));
        var secret = new EncryptedSecret(
            Convert.FromBase64String("ib0f22NHGaGS4Qi0ze5sVGbwr+joNsqXaT5A2bZdXD8="),
            Convert.FromBase64String("I5rEv3Dmi4t8uwD5"),
            Convert.FromBase64String("nUXvh1k0S2Q/v5vhvY32jw=="),
            "kat-2026");

        var plaintext = protector.Decrypt(secret, Guid.Parse("0199b1a0-0000-7000-8000-000000000001"), Guid.Parse("0199b1a0-0000-7000-8000-00000000000a"));

        Assert.Equal("Harbor-SFTP-2026! pässwörd ✓", plaintext);
    }

    private const string IntegrityMessage = "A stored secret value failed its integrity check, so it cannot be read.";

    [Fact]
    public void A_changed_nonce_or_tag_is_detected()
    {
        var protector = Protector("k1", ("k1", K1));
        var nonce = protector.Encrypt("value", RecordId, ItemId);
        nonce.Nonce[0] ^= 0x01;
        var tag = protector.Encrypt("value", RecordId, ItemId);
        tag.Tag[^1] ^= 0x80;

        Assert.Equal(IntegrityMessage, Assert.Throws<CryptographicException>(() => protector.Decrypt(nonce, RecordId, ItemId)).Message);
        Assert.Equal(IntegrityMessage, Assert.Throws<CryptographicException>(() => protector.Decrypt(tag, RecordId, ItemId)).Message);
    }

    [Fact]
    public void A_value_switched_to_another_configured_key_is_detected()
    {
        var protector = Protector("k1", ("k1", K1), ("k2", K2));
        var encrypted = protector.Encrypt("value", RecordId, ItemId);

        var error = Assert.Throws<CryptographicException>(() => protector.Decrypt(encrypted with { KeyId = "k2" }, RecordId, ItemId));

        Assert.Equal(IntegrityMessage, error.Message);
    }

    [Theory]
    [InlineData(0, 16)]
    [InlineData(11, 16)]
    [InlineData(13, 16)]
    [InlineData(12, 0)]
    [InlineData(12, 15)]
    [InlineData(12, 17)]
    public void A_nonce_or_tag_of_the_wrong_length_is_an_integrity_failure(int nonceLength, int tagLength)
    {
        var protector = Protector("k1", ("k1", K1));
        var encrypted = protector.Encrypt("value", RecordId, ItemId);
        var damaged = encrypted with { Nonce = new byte[nonceLength], Tag = new byte[tagLength] };

        var error = Assert.Throws<CryptographicException>(() => protector.Decrypt(damaged, RecordId, ItemId));

        Assert.Equal(IntegrityMessage, error.Message);
    }

    [Fact]
    public void A_value_with_a_lone_surrogate_cannot_be_encrypted()
    {
        var protector = Protector("k1", ("k1", K1));

        Assert.Throws<EncoderFallbackException>(() => protector.Encrypt("broken \ud800 value", RecordId, ItemId));
        Assert.False(SecretProtector.CanEncode("broken \udc00"));
        Assert.True(SecretProtector.CanEncode("fine 😀 value"));
    }

    [Fact]
    public void A_setting_decrypts_only_as_the_setting_it_was_encrypted_for()
    {
        var protector = Protector("k1", ("k1", K1));

        var encrypted = protector.EncryptSetting("relay-pass-1", "Reminders:SmtpPassword");

        Assert.Equal("relay-pass-1", protector.DecryptSetting(encrypted, "Reminders:SmtpPassword"));
        Assert.Throws<CryptographicException>(() => protector.DecryptSetting(encrypted, "Reminders:Other"));
        Assert.Throws<CryptographicException>(() => protector.Decrypt(encrypted, RecordId, ItemId));
        Assert.Throws<CryptographicException>(() => protector.DecryptSetting(protector.Encrypt("relay-pass-1", RecordId, ItemId), "Reminders:SmtpPassword"));
    }
}
