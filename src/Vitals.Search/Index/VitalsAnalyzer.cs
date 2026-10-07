using Lucene.Net.Analysis;
using Lucene.Net.Analysis.Core;
using Lucene.Net.Analysis.Miscellaneous;
using Lucene.Net.Analysis.Util;
using Lucene.Net.Util;

namespace Vitals.Search.Index;

/// <summary>
/// How text becomes words, the same way for documents and queries: runs of letters and digits (so
/// <c>sqlclus01-n1.riverton.example</c> is <c>sqlclus01</c>, <c>n1</c>, <c>riverton</c>, <c>example</c>, and
/// <c>svc_harbor_sftp</c> is <c>svc</c>, <c>harbor</c>, <c>sftp</c>), lower case, accents folded (<c>café</c> is
/// <c>cafe</c>). No stemming: partial words and typos are matched by prefix and fuzzy queries instead. A field's values
/// sit 100 positions apart, so a phrase never spans two values.
/// </summary>
public sealed class VitalsAnalyzer : Analyzer
{
    public static VitalsAnalyzer Instance { get; } = new();

    protected override TokenStreamComponents CreateComponents(string fieldName, TextReader reader)
    {
        var words = new WordTokenizer(reader);
        TokenStream stream = new LowerCaseFilter(LuceneVersion.LUCENE_48, words);
        stream = new ASCIIFoldingFilter(stream);
        return new TokenStreamComponents(words, stream);
    }

    public override int GetPositionIncrementGap(string fieldName) => 100;

    /// <summary>The words of <paramref name="text"/>, as the index holds them.</summary>
    public static List<string> Words(string text)
    {
        var words = new List<string>();
        using var stream = Instance.GetTokenStream(string.Empty, text);
        var term = stream.AddAttribute<Lucene.Net.Analysis.TokenAttributes.ICharTermAttribute>();
        stream.Reset();
        while (stream.IncrementToken())
        {
            words.Add(term.ToString());
        }

        stream.End();
        return words;
    }

    private sealed class WordTokenizer(TextReader reader) : CharTokenizer(LuceneVersion.LUCENE_48, reader)
    {
        protected override bool IsTokenChar(int c) => System.Text.Rune.TryCreate(c, out var rune) && System.Text.Rune.IsLetterOrDigit(rune);
    }
}
