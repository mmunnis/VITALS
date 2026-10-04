using Vitals.Core.Fields;

namespace Vitals.Core.Tests.Fields;

public class ValidatorsTests
{
    [Theory]
    [InlineData("10.20.4.11")]
    [InlineData("0.0.0.0")]
    [InlineData("255.255.255.255")]
    [InlineData("fe80::1")]
    [InlineData("2001:db8::8a2e:370:7334")]
    public void Accepts_ip_addresses(string ip) => Assert.True(Validators.IsIpAddress(ip));

    [Theory]
    [InlineData("10.20.4.311")]
    [InlineData("10.20.4")]
    [InlineData("10.20.4.11.5")]
    [InlineData("1")]
    [InlineData("abc")]
    [InlineData("10.20.4.-1")]
    [InlineData("[::1]")]
    [InlineData("[::1]:80")]
    [InlineData("fe80::1%")]
    [InlineData("fe80::1%eth0")]
    public void Rejects_bad_ip_addresses(string ip) => Assert.False(Validators.IsIpAddress(ip));

    [Fact]
    public void Ip_error_names_ipv4_for_dotted_numbers()
    {
        Assert.Equal("10.20.4.311 is not a valid IPv4 address.", Validators.IpAddressError("10.20.4.311"));
        Assert.Equal("abc is not a valid IP address.", Validators.IpAddressError("abc"));
    }

    [Theory]
    [InlineData("hrapp-p01.corp.riverton.gov")]
    [InlineData("localhost")]
    [InlineData("münchen.example")]
    [InlineData("a")]
    public void Accepts_host_names(string host) => Assert.True(Validators.IsHostName(host));

    [Theory]
    [InlineData("")]
    [InlineData("-bad.example")]
    [InlineData("bad-.example")]
    [InlineData("has space.example")]
    [InlineData("under_score.example")]
    [InlineData("a..b")]
    [InlineData("1.2.3.4")]
    [InlineData("10.20.4.311")]
    public void Rejects_bad_host_names(string host) => Assert.False(Validators.IsHostName(host));

    [Fact]
    public void Rejects_host_names_longer_than_253_characters()
    {
        var host = string.Join('.', Enumerable.Repeat(new string('a', 50), 6));
        Assert.False(Validators.IsHostName(host));
    }

    [Theory]
    [InlineData("https://harbor.riverton.gov", true)]
    [InlineData("http://x.example/path?q=1", true)]
    [InlineData("ftp://x.example", false)]
    [InlineData("harbor.riverton.gov", false)]
    [InlineData("javascript:alert(1)", false)]
    [InlineData("https://user:pass@x.example", false)]
    public void Checks_http_urls(string url, bool valid) => Assert.Equal(valid, Validators.IsHttpUrl(url));

    [Theory]
    [InlineData("dana.whitfield@riverton.gov", true)]
    [InlineData("Dana <dana@riverton.gov>", false)]
    [InlineData("not-an-email", false)]
    public void Checks_emails(string email, bool valid) => Assert.Equal(valid, Validators.IsEmail(email));

    [Theory]
    [InlineData("2026-10-15", true)]
    [InlineData("10/15/2026", false)]
    [InlineData("2026-13-01", false)]
    [InlineData("2026-02-30", false)]
    public void Checks_dates(string date, bool valid) => Assert.Equal(valid, Validators.TryParseDate(date, out _));
}
