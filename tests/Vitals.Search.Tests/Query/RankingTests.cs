using Vitals.Core.Search;
using Vitals.Search.Query;
using Vitals.Search.Tests.Support;

namespace Vitals.Search.Tests.Query;

/// <summary>
/// Ranking (sub-project 4 spec 4a and 6, the guide's cases): a name beats a long description, an alias counts as a
/// name, a knowledge entry's title ranks high, and an exact host, address, KB number or thumbprint ranks first; typos
/// and partial words are forgiven from 4 letters; phrases and exclusions work.
/// </summary>
public sealed class RankingTests : IDisposable
{
    private readonly Estate _estate = new();

    public void Dispose() => _estate.Dispose();

    private IReadOnlyList<SearchHit> Hits(string query) => _estate.Index.Search(new SearchRequest { Query = query }).Hits;

    [Fact]
    public void A_name_beats_a_long_description()
    {
        var hits = Hits("harbor");

        Assert.Equal(($"record:{_estate.Harbor.Id}", "Name"), (hits[0].Document.Id, hits[0].Reason));
        Assert.True(
            hits.ToList().FindIndex(h => h.Document.Id == $"record:{_estate.Harbor.Id}") < hits.ToList().FindIndex(h => h.Document.Record.Id == _estate.Erp.Id),
            "Harbor HR's name should rank above Riverton ERP's long description.");
    }

    [Fact]
    public void An_alias_finds_its_system_first()
    {
        var hit = Hits("HHR")[0];

        Assert.Equal(($"record:{_estate.Harbor.Id}", "Alias", "<mark>HHR</mark>"), (hit.Document.Id, hit.Reason, hit.Snippet));
    }

    [Fact]
    public void A_knowledge_entrys_title_ranks_high()
    {
        var hit = Hits("sftp timeout")[0];

        Assert.Equal((_estate.Kb31.Id, "KB title"), (hit.Document.Id, hit.Reason));
        Assert.Equal("Payroll export fails with <mark>SFTP</mark> <mark>timeout</mark>", hit.Snippet);
    }

    [Theory]
    [InlineData("sqlclus01-n1.riverton.example", "Host name")]
    [InlineData("SQLCLUS01-N1.riverton.example", "Host name")]
    [InlineData("sqlclus01-n1", "Host name")]
    [InlineData("10.20.30.41", "IP address")]
    public void An_exact_host_or_address_ranks_first(string query, string reason)
    {
        var hits = Hits(query);

        Assert.Equal((_estate.Server.Id, reason, true, 4), (hits[0].Document.Id, hits[0].Reason, hits[0].Exact, hits[0].Strength));
    }

    [Theory]
    [InlineData("KB-0031")]
    [InlineData("kb31")]
    [InlineData("kb-31")]
    public void A_knowledge_entrys_number_ranks_it_first(string query)
    {
        var hit = Hits(query)[0];

        Assert.Equal((_estate.Kb31.Id, "KB number", true), (hit.Document.Id, hit.Reason, hit.Exact));
    }

    [Fact]
    public void A_thumbprint_finds_its_certificate_first()
    {
        var hit = Hits(Estate.Thumbprint.Replace(":", string.Empty, StringComparison.Ordinal).ToLowerInvariant())[0];

        Assert.Equal((_estate.Certificate.Id, "Thumbprint"), (hit.Document.Id, hit.Reason));
    }

    [Fact]
    public void A_host_ranks_first_even_against_a_system_named_like_it()
    {
        var hits = Hits("sqlclus01-n1.riverton.example");

        Assert.Equal(_estate.Server.Id, hits[0].Document.Id);
        Assert.DoesNotContain(hits.Skip(1), h => h.Exact);
    }

    [Theory]
    [InlineData("payrol", "Payroll")]
    [InlineData("harbr", "Harbor")]
    [InlineData("timout", "timeout")]
    [InlineData("nrothwnid", "Northwind")]
    public void Typos_are_forgiven_one_edit_from_four_letters_and_two_from_eight(string query, string found)
    {
        Assert.Contains(Hits(query), h => h.Snippet.Contains($"<mark>{found}</mark>", StringComparison.Ordinal));
    }

    [Fact]
    public void Two_typos_in_a_word_under_eight_letters_or_any_in_one_under_four_are_not()
    {
        Assert.Empty(Hits("pyarlol"));
        Assert.Empty(Hits("hhx"));
    }

    [Fact]
    public void Partial_words_are_found_from_four_letters()
    {
        Assert.Equal($"record:{_estate.Harbor.Id}", Hits("harb")[0].Document.Id);
        Assert.Empty(Hits("har"));
    }

    [Fact]
    public void A_quoted_phrase_must_be_there_as_written()
    {
        Assert.Equal([_estate.Kb31.Id], Hits("\"export fails\"").Select(h => h.Document.Id));
        Assert.Empty(Hits("\"fails export\""));
    }

    [Fact]
    public void An_excluded_word_leaves_out_every_hit_that_has_it()
    {
        var hits = Hits("payroll -sftp");

        Assert.NotEmpty(hits);
        Assert.DoesNotContain(hits, h => h.Document.Parts.Any(p => p.Text.Contains("SFTP", StringComparison.OrdinalIgnoreCase)));
    }

    [Fact]
    public void Of_three_words_or_more_a_hit_has_at_least_half()
    {
        Assert.Empty(Hits("harbor zebra quagga"));
        Assert.NotEmpty(Hits("harbor payroll quagga"));
        Assert.NotEmpty(Hits("harbor zebra"));
    }

    [Theory]
    [InlineData("*")]
    [InlineData("harb* OR pay~2 AND /pay.*/ (x) [a TO z] {b} +c -d ^e \\ title:payroll name:\"Harbor\"")]
    [InlineData("\"")]
    public void Query_syntax_is_never_run(string query)
    {
        var results = _estate.Index.Search(new SearchRequest { Query = query });

        Assert.DoesNotContain(results.Hits, h => h.Document.Record.IsArchived);
    }

    [Fact]
    public void Lucene_operators_are_words_like_any_other()
    {
        Assert.Equal(Hits("harbor").Select(h => h.Document.Id), Hits("harbor*").Select(h => h.Document.Id));
        Assert.Empty(Hits("title:payroll"));
    }
}
