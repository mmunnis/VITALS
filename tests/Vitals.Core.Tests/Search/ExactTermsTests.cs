using Vitals.Core.Search;

namespace Vitals.Core.Tests.Search;

/// <summary>Exact terms are written the same way when indexed and when read from a query (sub-project 4 spec 4a).</summary>
public class ExactTermsTests
{
    [Theory]
    [InlineData("SQLCLUS01-N1.riverton.example.", "host:sqlclus01-n1.riverton.example")]
    [InlineData("10.020.30.4", "ip:10.20.30.4")]
    [InlineData("FE80:0:0::1", "ip:fe80::1")]
    public void Hosts_and_addresses_are_written_one_way(string written, string term)
    {
        Assert.Contains(term, ExactTerms.Of(written).Select(t => t.Term));
    }

    [Theory]
    [InlineData("KB-0031")]
    [InlineData("kb31")]
    [InlineData("Kb-31")]
    public void Knowledge_numbers_are_recognised_however_they_are_typed(string written)
    {
        Assert.Contains(ExactTerms.Knowledge(31), ExactTerms.Of(written));
        Assert.Equal(new ExactTerm("kb:31", "KB number"), ExactTerms.Knowledge(31));
    }

    [Theory]
    [InlineData("3A:7F:00:11:22:33:44:55:66:77:88:99:AA:BB:CC:DD:EE:FF:01:02")]
    [InlineData("3a7f00112233445566778899aabbccddeeff0102")]
    public void Thumbprints_are_recognised_with_or_without_separators(string written)
    {
        Assert.Contains(new ExactTerm("thumb:3a7f00112233445566778899aabbccddeeff0102", "Thumbprint"), ExactTerms.Of(written));
    }

    [Theory]
    [InlineData("HRSQL-P01.corp.riverton.example.", "host:hrsql-p01")]
    [InlineData("sqlclus01-n1.riverton.example", "host:sqlclus01-n1")]
    [InlineData("web01.riverton.example", "host:web01")]
    public void A_hosts_first_label_with_a_digit_is_a_host_name_too(string host, string label)
    {
        var whole = ExactTerms.Host(host);

        Assert.Equal([whole, new ExactTerm(label, "Host name", whole.Term["host:".Length..])], ExactTerms.Hosts(host));
        Assert.Contains(new ExactTerm(label, "Host name"), ExactTerms.Of(label["host:".Length..]));
    }

    [Theory]
    [InlineData("harbor.riverton.example")]
    [InlineData("payroll-db.corp.riverton.example")]
    [InlineData("hrsql-p01")]
    public void A_first_label_that_is_a_word_or_the_whole_name_adds_nothing(string host)
    {
        Assert.Equal([ExactTerms.Host(host)], ExactTerms.Hosts(host));
    }

    [Fact]
    public void A_plain_word_is_only_a_host_name_and_an_external_id()
    {
        Assert.Equal(
            [new ExactTerm("host:harbor", "Host name"), new ExactTerm("ext:harbor", "External ID")],
            ExactTerms.Of("Harbor"));
        Assert.Equal([new ExactTerm("ext:c#", "External ID")], ExactTerms.Of("C#"));
        Assert.Null(ExactTerms.Thumbprint("not a thumbprint"));
    }
}
