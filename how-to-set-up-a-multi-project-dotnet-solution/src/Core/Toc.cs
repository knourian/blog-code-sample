using System.Text;
using Markdig;
using Markdig.Extensions.AutoIdentifiers;
using Markdig.Renderers;
using Markdig.Renderers.Html;
using Markdig.Syntax;

namespace Core;

/// <summary>Builds a Markdown table of contents from document headings.</summary>
public static class Toc
{
    private static readonly MarkdownPipeline Pipeline = new MarkdownPipelineBuilder()
        .UseAutoIdentifiers(AutoIdentifierOptions.GitHub).Build();

    /// <summary>Returns a nested list of links, or an empty string when the document has no headings.</summary>
    public static string Generate(string markdown)
    {
        var result = new StringBuilder();
        var ancestors = new Stack<int>();
        foreach (var heading in Markdown.Parse(markdown, Pipeline).Descendants<HeadingBlock>())
        {
            while (ancestors.TryPeek(out var level) && level >= heading.Level)
                ancestors.Pop();

            using var text = new StringWriter();
            var renderer = new HtmlRenderer(text) { EnableHtmlForInline = false, EnableHtmlEscape = false };
            renderer.Render(heading.Inline!);
            result.Append(' ', ancestors.Count * 2).Append("- [");
            foreach (var ch in text.ToString().ReplaceLineEndings(" "))
            {
                if ("\\[]<>*&_`~".Contains(ch, StringComparison.Ordinal))
                    result.Append('\\');
                result.Append(ch);
            }
            result.Append("](#").Append(heading.GetAttributes().Id).Append(")\n");
            ancestors.Push(heading.Level);
        }
        return result.ToString();
    }
}
