using System.Text;
using System.Text.RegularExpressions;
using AngleSharp.Dom;
using AngleSharp.Html.Parser;
using Ganss.Xss;

namespace Vitals.Core.RichText;

/// <summary>
/// Rich text is stored as a restricted HTML subset (spec 4.4). Everything else is removed on save.
/// Images may only reference VITALS attachments ("attachment:{id}").
/// </summary>
public static partial class RichTextSanitizer
{
    public const string AttachmentScheme = "attachment";

    private static readonly string[] Tags =
        ["p", "h3", "h4", "strong", "em", "code", "pre", "ul", "ol", "li", "a", "blockquote", "table", "thead", "tbody", "tr", "th", "td", "br", "img"];

    private static readonly HashSet<string> Schemes = ["http", "https", "mailto", AttachmentScheme];

    private static readonly HashSet<string> DropWithContent =
        ["script", "style", "template", "noscript", "title", "textarea", "xmp", "iframe", "object", "embed", "svg", "math", "head"];

    private static readonly HtmlSanitizer Sanitizer = Create();

    public static IReadOnlyList<string> AllowedTags => Tags;

    public static string Sanitize(string html) => Sanitizer.Sanitize(html).Trim();

    public static string ToPlainText(string html) => Analyze(html).PlainText;

    public static bool HasImage(string html) => Analyze(html).HasImage;

    /// <summary>Greatest element nesting depth below the body (plain text is 0).</summary>
    public static int MaxDepth(string html) => Analyze(html).Depth;

    internal static Analysis Analyze(string html)
    {
        var body = new HtmlParser().ParseDocument(html).Body;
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
