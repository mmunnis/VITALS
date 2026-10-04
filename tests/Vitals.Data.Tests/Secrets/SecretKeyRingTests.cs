using Microsoft.Extensions.Configuration;
using Vitals.Data.Secrets;

namespace Vitals.Data.Tests.Secrets;

public class SecretKeyRingTests
{
    private static readonly string K1 = Convert.ToBase64String(Enumerable.Range(1, 32).Select(i => (byte)i).ToArray());
    private static readonly string K2 = Convert.ToBase64String(Enumerable.Range(101, 32).Select(i => (byte)i).ToArray());

    private static IConfiguration Settings(params (string Key, string? Value)[] settings) =>
        new ConfigurationBuilder().AddInMemoryCollection(settings.Select(s => new KeyValuePair<string, string?>(s.Key, s.Value))).Build();

    [Fact]
    public void Reads_the_active_key_and_every_configured_key()
    {
        var ring = SecretKeyRing.FromConfiguration(Settings(("Secrets:ActiveKeyId", "k2"), ("Secrets:Keys:k1", K1), ("Secrets:Keys:k2", K2)));

        Assert.Equal("k2", ring.ActiveKeyId);
        Assert.Equal(["k1", "k2"], ring.KeyIds.Order(StringComparer.Ordinal));
        Assert.True(ring.Has("K1"));
    }

    [Fact]
    public void Nothing_configured_names_the_settings_to_set()
    {
        var error = Assert.Throws<InvalidOperationException>(() => SecretKeyRing.FromConfiguration(Settings()));

        Assert.Equal(SecretKeyRing.NotConfiguredMessage, error.Message);
        Assert.Contains("Secrets__ActiveKeyId", error.Message, StringComparison.Ordinal);
        Assert.False(SecretKeyRing.IsConfigured(Settings()));
    }

    [Fact]
    public void An_active_key_id_without_its_key_is_refused()
    {
        var error = Assert.Throws<InvalidOperationException>(() => SecretKeyRing.FromConfiguration(Settings(("Secrets:ActiveKeyId", "k2"), ("Secrets:Keys:k1", K1))));

        Assert.Equal("Secrets:ActiveKeyId does not match any key under Secrets:Keys. Set it to the id of one of them.", error.Message);
        Assert.DoesNotContain("k2", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Keys_without_an_active_key_id_are_refused()
    {
        var settings = Settings(("Secrets:Keys:k1", K1));

        var error = Assert.Throws<InvalidOperationException>(() => SecretKeyRing.FromConfiguration(settings));

        Assert.Equal("Secrets:ActiveKeyId is not set. Set it to the id of one of the keys under Secrets:Keys.", error.Message);
        Assert.True(SecretKeyRing.IsConfigured(settings));
    }

    [Theory]
    [InlineData("c2hvcnQ=")]
    [InlineData("AAECAwQFBgcICQoLDA0ODw==")]
    [InlineData("not base64 at all!")]
    public void A_key_that_is_not_32_bytes_of_base64_is_refused_without_echoing_it(string key)
    {
        var error = Assert.Throws<InvalidOperationException>(() => SecretKeyRing.FromConfiguration(Settings(("Secrets:ActiveKeyId", "k1"), ("Secrets:Keys:k1", key))));

        Assert.Equal("Secrets:Keys:k1 must be a base64-encoded 32-byte (256-bit) key.", error.Message);
        Assert.DoesNotContain(key, error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_48_byte_key_is_refused()
    {
        var key = Convert.ToBase64String(new byte[48]);

        var error = Assert.Throws<InvalidOperationException>(() => SecretKeyRing.FromConfiguration(Settings(("Secrets:ActiveKeyId", "k1"), ("Secrets:Keys:k1", key))));

        Assert.Equal("Secrets:Keys:k1 must be a base64-encoded 32-byte (256-bit) key.", error.Message);
    }

    [Fact]
    public void A_64_character_key_id_is_accepted_and_a_65_character_one_is_refused()
    {
        Assert.Equal(new string('k', 64), SecretKeyRing.Create(new string('k', 64), [(new string('k', 64), K1)]).ActiveKeyId);

        var longId = new string('k', 65);
        var error = Assert.Throws<InvalidOperationException>(() => SecretKeyRing.Create(longId, [(longId, K1)]));
        Assert.Contains("is not a valid secret key id", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void The_active_key_id_value_is_not_echoed_in_messages()
    {
        var error = Assert.Throws<InvalidOperationException>(() => SecretKeyRing.FromConfiguration(Settings(("Secrets:ActiveKeyId", "oops-typo"), ("Secrets:Keys:k1", K1))));

        Assert.Equal("Secrets:ActiveKeyId does not match any key under Secrets:Keys. Set it to the id of one of them.", error.Message);
        Assert.DoesNotContain("oops-typo", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_key_id_with_other_characters_is_refused()
    {
        var error = Assert.Throws<InvalidOperationException>(() => SecretKeyRing.Create("k 1", [("k 1", K1)]));

        Assert.Equal("'k 1' is not a valid secret key id. Use up to 64 letters, digits, dots, dashes or underscores.", error.Message);
        Assert.Throws<InvalidOperationException>(() => SecretKeyRing.Create("k1\n", [("k1\n", K1)]));
        Assert.Throws<InvalidOperationException>(() => SecretKeyRing.Create(new string('k', 65), [(new string('k', 65), K1)]));
    }

    [Fact]
    public void A_blank_key_is_ignored_so_an_old_key_can_be_switched_off()
    {
        var ring = SecretKeyRing.FromConfiguration(Settings(("Secrets:ActiveKeyId", "k2"), ("Secrets:Keys:k1", ""), ("Secrets:Keys:k2", K2)));

        Assert.Equal(["k2"], ring.KeyIds);
        Assert.False(SecretKeyRing.IsConfigured(Settings(("Secrets:Keys:k1", " "))));
    }

    [Fact]
    public void New_keys_are_random_32_byte_keys()
    {
        var first = SecretKeyRing.NewKey();

        Assert.Equal(32, Convert.FromBase64String(first).Length);
        Assert.NotEqual(first, SecretKeyRing.NewKey());
        Assert.Equal("dev", SecretKeyRing.Create("dev", [("dev", first)]).ActiveKeyId);
    }
}
