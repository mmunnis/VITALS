using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;
using AngleSharp;
using AngleSharp.Dom;
using AngleSharp.Html.Dom;
using AngleSharp.Html.Parser;
using AngleSharp.Io;
using Ganss.Xss;

namespace Vitals.Core.RichText;

/// <summary>
/// Rich text is stored as a restricted HTML subset (spec 4.4). Everything else is removed on save.
/// Images may only reference VITALS attachments ("attachment:{id}").
/// </summary>
public enum RichTextProblem
{
    None,
    TooLong,
    TooDeep,
    TooComplex,
}

public sealed record RichTextResult(string Html, string PlainText, bool HasImage, RichTextProblem Problem);

public static partial class RichTextSanitizer
{
    private static readonly AsyncLocal<TimeSpan?> BudgetOverride = new();

    public const string AttachmentScheme = "attachment";

    private static readonly string[] Tags =
        ["p", "h3", "h4", "strong", "em", "code", "pre", "ul", "ol", "li", "a", "blockquote", "table", "thead", "tbody", "tr", "th", "td", "br", "img"];

    private static readonly HashSet<string> Schemes = ["http", "https", "mailto", AttachmentScheme];

    private static readonly HashSet<string> DropWithContent =
        ["script", "style", "template", "noscript", "noembed", "noframes", "isindex", "title", "textarea", "xmp", "iframe", "object", "embed", "svg", "math", "head"];

    private static readonly HashSet<string> NoNesting = new(StringComparer.OrdinalIgnoreCase)
    {
        "area", "base", "br", "col", "embed", "hr", "img", "input", "link", "meta", "source", "track", "wbr",
        "p", "li", "dt", "dd", "tr", "td", "th", "option",
    };

    private static readonly HtmlSanitizer Sanitizer = Create();

    public static IReadOnlyList<string> AllowedTags => Tags;

    /// <summary>
    /// Time allowed for parsing one piece of untrusted markup. Setting it applies to the current execution flow only
    /// (so a test can shrink it without affecting tests that run in parallel).
    /// </summary>
    internal static TimeSpan ParseBudget
    {
        get => BudgetOverride.Value ?? TimeSpan.FromSeconds(2);
        set => BudgetOverride.Value = value;
    }

    /// <summary>
    /// Sanitizes untrusted markup under limits: length, nesting depth (checked on the real parse tree) and a parse time budget.
    /// </summary>
    public static RichTextResult Process(string raw, int maxLength, int maxDepth)
    {
        if (raw.Length > maxLength)
        {
            return Rejected(RichTextProblem.TooLong);
        }

        if (EstimateDepth(raw) > maxDepth)
        {
            return Rejected(RichTextProblem.TooDeep);
        }

        try
        {
            using var source = new DeadlineStream(Encoding.UTF8.GetBytes(raw), ParseBudget);

            // AngleSharp never checks a token for string input, and it honours any <meta charset> in the markup (Word
            // pastes always carry one), which would re-decode the UTF-8 text as something else. So the markup is opened
            // as a UTF-8 response whose stream enforces the deadline on every read, aborting the parse mid-way.
            // GetAwaiter().GetResult() is safe here: ASP.NET Core has no synchronization context and parsing is CPU-bound.
            using var context = BrowsingContext.New(Configuration.Default);
            using var document = (IHtmlDocument)context
                .OpenAsync(response => response.Content(source).Header(HeaderNames.ContentType, "text/html; charset=utf-8"), CancellationToken.None)
                .GetAwaiter()
                .GetResult();

            // Everything the result needs is copied out into strings before the document and context are disposed.
            if (AnalyzeBody(document.Body).Depth > maxDepth)
            {
                return Rejected(RichTextProblem.TooDeep);
            }

            if (document.Body is not { } body)
            {
                return new RichTextResult(string.Empty, string.Empty, false, RichTextProblem.None);
            }

            var sanitized = Sanitizer.SanitizeDom(document, body).Body;
            var analysis = AnalyzeBody(sanitized);
            return new RichTextResult(sanitized?.InnerHtml.Trim() ?? string.Empty, analysis.PlainText, analysis.HasImage, RichTextProblem.None);
        }
        catch (OperationCanceledException)
        {
            return Rejected(RichTextProblem.TooComplex);
        }
    }

    /// <summary>Serves the markup in small pieces and throws once the deadline has passed, so the check is deterministic.</summary>
    private sealed class DeadlineStream(byte[] bytes, TimeSpan budget) : MemoryStream(bytes, writable: false)
    {
        private const int MaxRead = 2048;

        private readonly long _deadline = Stopwatch.GetTimestamp() + (long)(budget.TotalSeconds * Stopwatch.Frequency);

        public override int Read(byte[] buffer, int offset, int count)
        {
            CheckDeadline();
            return base.Read(buffer, offset, Math.Min(count, MaxRead));
        }

        public override int Read(Span<byte> buffer)
        {
            CheckDeadline();
            return base.Read(buffer[..Math.Min(buffer.Length, MaxRead)]);
        }

        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
        {
            CheckDeadline();
            return base.ReadAsync(buffer, offset, Math.Min(count, MaxRead), cancellationToken);
        }

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            CheckDeadline();
            return base.ReadAsync(buffer[..Math.Min(buffer.Length, MaxRead)], cancellationToken);
        }

        private void CheckDeadline()
        {
            if (Stopwatch.GetTimestamp() >= _deadline)
            {
                throw new OperationCanceledException("The parse time budget was exceeded.");
            }
        }
    }

    private static RichTextResult Rejected(RichTextProblem problem) => new(string.Empty, string.Empty, false, problem);

    /// <summary>Sanitizes through the same path as <see cref="Process"/>, without limits other than the parse deadline.</summary>
    internal static string Sanitize(string html)
    {
        var result = Process(html, int.MaxValue, int.MaxValue);
        return result.Problem == RichTextProblem.None
            ? result.Html
            : throw new InvalidOperationException($"The markup could not be sanitized: {result.Problem}.");
    }

    /// <summary>Only call on HTML that has already been sanitized by Process; it parses without a time budget.</summary>
    public static string ToPlainText(string html) => Analyze(html).PlainText;

    internal static bool HasImage(string html) => Analyze(html).HasImage;

    /// <summary>Greatest element nesting depth below the body (plain text is 0).</summary>
    internal static int MeasureDepth(string html) => Analyze(html).Depth;

    /// <summary>
    /// Cheap linear estimate of element nesting that never parses the markup, so it is safe to run on hostile input.
    /// Void, self-closing and auto-closing elements (p, li, td ...) do not count as nesting.
    /// </summary>
    internal static int EstimateDepth(string html)
    {
        var depth = 0;
        var max = 0;
        var i = 0;
        while (i < html.Length)
        {
            if (html[i] != '<' || i + 1 >= html.Length)
            {
                i++;
                continue;
            }

            var next = html[i + 1];
            if (html.AsSpan(i).StartsWith("<!--", StringComparison.Ordinal))
            {
                var end = html.IndexOf("-->", i + 4, StringComparison.Ordinal);
                i = end < 0 ? html.Length : end + 3;
            }
            else if (next == '!' || next == '?')
            {
                var end = html.IndexOf('>', i + 2);
                i = end < 0 ? html.Length : end + 1;
            }
            else if (next == '/' && i + 2 < html.Length && char.IsAsciiLetter(html[i + 2]))
            {
                var nameEnd = TagNameEnd(html, i + 2);
                if (!NoNesting.Contains(html[(i + 2)..nameEnd]) && depth > 0)
                {
                    depth--;
                }

                var end = html.IndexOf('>', nameEnd);
                i = end < 0 ? html.Length : end + 1;
            }
            else if (char.IsAsciiLetter(next))
            {
                var nameEnd = TagNameEnd(html, i + 1);
                var name = html[(i + 1)..nameEnd];
                var close = TagEnd(html, nameEnd);
                var terminated = close < html.Length;
                var selfClosing = terminated && html[close - 1] == '/';
                if (terminated && !selfClosing && !NoNesting.Contains(name))
                {
                    depth++;
                    max = Math.Max(max, depth);
                }

                i = terminated ? close + 1 : html.Length;
            }
            else
            {
                i++;
            }
        }

        return max;
    }

    private static int TagNameEnd(string html, int start)
    {
        var i = start;
        while (i < html.Length && !char.IsWhiteSpace(html[i]) && html[i] != '/' && html[i] != '>')
        {
            i++;
        }

        return i;
    }

    /// <summary>Index of the '>' closing a start tag (quoted attribute values may contain '>'), or the length if unterminated.</summary>
    private static int TagEnd(string html, int start)
    {
        var quote = '\0';
        for (var i = start; i < html.Length; i++)
        {
            var c = html[i];
            if (quote != '\0')
            {
                if (c == quote)
                {
                    quote = '\0';
                }
            }
            else if (c is '"' or '\'')
            {
                quote = c;
            }
            else if (c == '>')
            {
                return i;
            }
        }

        return html.Length;
    }

    internal static Analysis Analyze(string html) => AnalyzeBody(new HtmlParser().ParseDocument(html).Body);

    private static Analysis AnalyzeBody(IElement? body)
    {
        var builder = new StringBuilder();
        var hasImage = false;
        var maxDepth = 0;
        if (body is not null)
        {
            // Iterative walk: untrusted input can be nested far deeper than the call stack allows.
            var pending = new Stack<(INode Node, int Depth)>();
            pending.Push((body, 0));
            while (pending.Count > 0)
            {
                var (node, depth) = pending.Pop();
                if (node is IText text)
                {
                    builder.Append(text.Data).Append(' ');
                    continue;
                }

                if (node is IElement element)
                {
                    maxDepth = Math.Max(maxDepth, depth);
                    hasImage |= element.LocalName == "img" && element.HasAttribute("src");
                }

                for (var i = node.ChildNodes.Length - 1; i >= 0; i--)
                {
                    pending.Push((node.ChildNodes[i], depth + 1));
                }
            }
        }

        return new Analysis(Whitespace().Replace(builder.ToString(), " ").Trim(), hasImage, maxDepth);
    }

    internal readonly record struct Analysis(string PlainText, bool HasImage, int Depth);

    private static HtmlSanitizer Create()
    {
        var sanitizer = new HtmlSanitizer { KeepChildNodes = true };
        sanitizer.AllowedTags.Clear();
        foreach (var tag in Tags)
        {
            sanitizer.AllowedTags.Add(tag);
        }

        sanitizer.AllowedAttributes.Clear();
        sanitizer.AllowedAttributes.Add("href");
        sanitizer.AllowedAttributes.Add("src");
        sanitizer.AllowedAttributes.Add("alt");
        sanitizer.AllowedSchemes.Clear();
        foreach (var scheme in Schemes)
        {
            sanitizer.AllowedSchemes.Add(scheme);
        }

        sanitizer.AllowedCssProperties.Clear();
        sanitizer.AllowedAtRules.Clear();
        sanitizer.RemovingTag += (_, e) =>
        {
            if (DropWithContent.Contains(e.Tag.LocalName))
            {
                e.Tag.InnerHtml = string.Empty;
            }
        };
        sanitizer.FilterUrl += (_, e) =>
        {
            e.SanitizedUrl = e.SanitizedUrl is null
                ? null
                : FilterUrl(e.SanitizedUrl, string.Equals(e.Tag.LocalName, "img", StringComparison.OrdinalIgnoreCase));
        };
        sanitizer.PostProcessDom += (_, e) =>
        {
            foreach (var image in e.Document.QuerySelectorAll("img:not([src])").ToList())
            {
                image.Remove();
            }
        };
        return sanitizer;
    }

    private static string? FilterUrl(string url, bool image)
    {
        url = url.Trim();
        var colon = url.IndexOf(':', StringComparison.Ordinal);
        if (colon <= 0)
        {
            return null;
        }

        var scheme = url[..colon].ToLowerInvariant();
        if (!Schemes.Contains(scheme))
        {
            return null;
        }

        if (scheme == AttachmentScheme)
        {
            return Guid.TryParse(url[(colon + 1)..], out var id) ? $"{AttachmentScheme}:{id}" : null;
        }

        if (image)
        {
            return null;
        }

        if (scheme == "mailto")
        {
            return url;
        }

        return Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Host.Length > 0 && uri.UserInfo.Length == 0 ? url : null;
    }

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();
}
