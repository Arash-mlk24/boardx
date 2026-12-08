using System.Text.RegularExpressions;
using Markdig;
using Microsoft.AspNetCore.Components;

namespace BoardX.Helpers;

public static partial class MarkdownHelper
{
    private static readonly MarkdownPipeline Pipeline = new MarkdownPipelineBuilder()
        .UseAdvancedExtensions()
        .DisableHtml()
        .Build();

    public static MarkupString ToHtml(string? markdown)
    {
        var html = Markdown.ToHtml(markdown ?? string.Empty, Pipeline);
        return new MarkupString(UnsafeHref().Replace(html, "href=\"#"));
    }

    public static string ToPlainText(string? markdown) =>
        Markdown.ToPlainText(markdown ?? string.Empty, Pipeline).Trim();

    [GeneratedRegex(@"href=""\s*(javascript|data|vbscript):", RegexOptions.IgnoreCase)]
    private static partial Regex UnsafeHref();
}
