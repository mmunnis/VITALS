using Vitals.Core.Fields;

namespace Vitals.Core.Tests.Fields;

public class KeyRulesTests
{
    [Theory]
    [InlineData("a")]
    [InlineData("serviceNowCi")]
    [InlineData("x1")]
    public void Accepts_valid_keys(string key) => Assert.True(KeyRules.IsValid(key));

    [Theory]
    [InlineData("")]
    [InlineData("1abc")]
    [InlineData("Abc")]
    [InlineData("has_underscore")]
    [InlineData("has-dash")]
    [InlineData("abc\n")]
    public void Rejects_invalid_keys(string key) => Assert.False(KeyRules.IsValid(key));

    [Fact]
    public void Enforces_maximum_length()
    {
        Assert.True(KeyRules.IsValid("a" + new string('b', 63)));
        Assert.False(KeyRules.IsValid("a" + new string('b', 64)));
    }

    [Fact]
    public void MakeUnique_appends_suffix_then_counter()
    {
        Assert.Equal("vendorRecord", KeyRules.MakeUnique("vendor", "Record", new HashSet<string>()));
        Assert.Equal("vendorRecord2", KeyRules.MakeUnique("vendor", "Record", new HashSet<string> { "vendorRecord" }));
    }

    [Fact]
    public void MakeUnique_trims_long_keys_to_fit()
    {
        var key = KeyRules.MakeUnique("a" + new string('b', 63), "Record", new HashSet<string>());
        Assert.Equal(64, key.Length);
        Assert.EndsWith("Record", key);
        Assert.True(KeyRules.IsValid(key));
    }

    [Fact]
    public void MakeUnique_rejects_invalid_input()
    {
        var taken = new HashSet<string>();
        Assert.Throws<ArgumentException>(() => KeyRules.MakeUnique("", "Record", taken));
        Assert.Throws<ArgumentException>(() => KeyRules.MakeUnique("Vendor", "Record", taken));
        Assert.Throws<ArgumentException>(() => KeyRules.MakeUnique("vendor", "_x", taken));
    }
}
