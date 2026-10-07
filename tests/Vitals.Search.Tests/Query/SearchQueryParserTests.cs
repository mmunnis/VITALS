using Vitals.Search.Query;

namespace Vitals.Search.Tests.Query;

/// <summary>Plain words, quoted phrases, "-word" exclusions, and nothing else (sub-project 4 spec 4a, "Query syntax", and 5).</summary>
public class SearchQueryParserTests
{
    [Fact]
    public void Plain_words_phrases_and_exclusions_are_taken_apart()
    {
        var query = SearchQueryParser.Parse("""  sftp  "connection timed out" -dev -"test server" timeout  """);

        Assert.Equal(["sftp", "timeout"], query.Words);
        Assert.Equal(["connection timed out"], query.Phrases);
        Assert.Equal(["dev", "test server"], query.Excluded);
        Assert.Equal(0, query.IgnoredWords);
    }

    [Theory]
    [InlineData("harbor* ?ayroll", new[] { "harbor*", "?ayroll" })]
    [InlineData("host:sqlclus01 AND (title:x OR y)", new[] { "host:sqlclus01", "AND", "(title:x", "OR", "y)" })]
    [InlineData("payrol~2 /pay.*/ +must ^boost \\escape", new[] { "payrol~2", "/pay.*/", "+must", "^boost", "\\escape" })]
    public void Lucene_syntax_means_nothing_and_stays_part_of_the_words(string typed, string[] words)
    {
        var query = SearchQueryParser.Parse(typed);

        Assert.Equal(words, query.Words);
        Assert.Empty(query.Phrases);
        Assert.Empty(query.Excluded);
    }

    [Fact]
    public void An_unclosed_quote_runs_to_the_end_and_a_lone_minus_or_empty_quotes_are_nothing()
    {
        var query = SearchQueryParser.Parse("""restart - "" "payroll export""");

        Assert.Equal(["restart"], query.Words);
        Assert.Equal(["payroll export"], query.Phrases);
        Assert.Empty(query.Excluded);
    }

    [Fact]
    public void Repeated_words_count_once_whatever_their_case()
    {
        Assert.Equal(["Harbor", "hr"], SearchQueryParser.Parse("Harbor harbor HARBOR hr").Words);
    }

    [Fact]
    public void Words_past_the_sixteenth_are_left_out_and_counted()
    {
        var query = SearchQueryParser.Parse(string.Join(' ', Enumerable.Range(1, 20).Select(i => $"w{i}")));

        Assert.Equal(16, query.Words.Count);
        Assert.Equal("w16", query.Words[^1]);
        Assert.Equal(4, query.IgnoredWords);
    }

    [Fact]
    public void Nothing_to_find_is_an_empty_query()
    {
        Assert.True(SearchQueryParser.Parse("   ").IsEmpty);
        Assert.True(SearchQueryParser.Parse(null).IsEmpty);
        Assert.True(SearchQueryParser.Parse("-dev -test").IsEmpty);
        Assert.False(SearchQueryParser.Parse("\"export fails\"").IsEmpty);
    }

    [Fact]
    public void A_query_longer_than_200_characters_is_refused()
    {
        Assert.Equal(200, SearchQueryParser.Parse(new string('a', 200)).Words[0].Length);
        Assert.Throws<ArgumentException>(() => SearchQueryParser.Parse(new string('a', 201)));
    }
}
