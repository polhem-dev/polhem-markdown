namespace Polhem.Markdown.UnitTests.Output;

/// <summary>HTML written with images read asynchronously (polhem-dev/polhem-markdown#187).</summary>
public class MarkdownHtmlAsyncTests
{
    private static readonly MarkdownImageContent s_png = new("image/png", new byte[] { 1, 2, 3 });

    [Fact(DisplayName = "A page embeds the images read for it, asks for each source once, and keeps as a link one that could not be read")]
    public async Task ToPageAsync_EmbedsReadImages()
    {
        var asked = new List<Uri>();
        var html = await MarkdownHtml.ToPageAsync(
            "# Guide\n\n![a](https://example.com/a.png) ![again](https://example.com/a.png) ![b](https://example.com/b.png)",
            (source, _) =>
            {
                lock (asked)
                {
                    asked.Add(source);
                }
                return ValueTask.FromResult(source.AbsolutePath == "/a.png" ? s_png : null);
            },
            htmlOptions: new MarkdownHtmlOptions { Title = "Notes", Language = "en", StyleSheet = ".pmd { color: red; }", ShowHeadingRules = true });

        Assert.Equal(2, html.Split("src=\"data:image/png;base64,AQID\"").Length - 1);
        Assert.Contains("src=\"https://example.com/b.png\"", html, StringComparison.Ordinal);
        Assert.Equal(2, asked.Count);
        Assert.Contains("<title>Notes</title>", html, StringComparison.Ordinal);
        Assert.Contains("<html lang=\"en\">", html, StringComparison.Ordinal);
        Assert.Contains(".pmd { color: red; }", html, StringComparison.Ordinal);
        Assert.Contains("<body>\n<div class=\"pmd pmd-heading-rules\">", html, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "A fragment written with images read asynchronously is the one written with the same images given at once")]
    public async Task ToFragmentAsync_MatchesToFragment()
    {
        const string Markdown = "<picture><source media=\"(prefers-color-scheme: dark)\" srcset=\"https://example.com/d.png\"><img src=\"https://example.com/l.png\" alt=\"logo\"></picture>\n\n![x](https://example.com/x.png)";

        var html = await MarkdownHtml.ToFragmentAsync(Markdown, (_, _) => ValueTask.FromResult<MarkdownImageContent?>(s_png));

        Assert.Equal(MarkdownHtml.ToFragment(Markdown, htmlOptions: new MarkdownHtmlOptions { ImageContent = _ => s_png }), html);
        Assert.Equal(3, html.Split("data:image/png;base64,AQID").Length - 1);
    }

    [Fact(DisplayName = "No image the policy refused is read")]
    public async Task ToFragmentAsync_OnlyAllowedSources()
    {
        var asked = 0;

        var html = await MarkdownHtml.ToFragmentAsync(
            "![local](file:///etc/passwd) ![remote](http://example.com/a.png)",
            (_, _) =>
            {
                Interlocked.Increment(ref asked);
                return ValueTask.FromResult<MarkdownImageContent?>(s_png);
            });

        Assert.Equal(0, asked);
        Assert.DoesNotContain("<img", html, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "Images are read a few at a time, not all at once")]
    public async Task ToFragmentAsync_ReadsAFewAtATime()
    {
        var markdown = string.Join(' ', Enumerable.Range(1, 12).Select(i => $"![{i}](https://example.com/{i}.png)"));
        var reading = 0;
        var most = 0;

        await MarkdownHtml.ToFragmentAsync(
            markdown,
            async (_, token) =>
            {
                var now = Interlocked.Increment(ref reading);
                InterlockedMax(ref most, now);
                await Task.Delay(20, token);
                Interlocked.Decrement(ref reading);
                return s_png;
            });

        Assert.InRange(most, 2, 4);
    }

    [Fact(DisplayName = "Cancelling ends the reads, and an exception from the reader ends the call")]
    public async Task ToPageAsync_CancelledOrFailed()
    {
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => MarkdownHtml.ToPageAsync(
            "![a](https://example.com/a.png)", (_, _) => ValueTask.FromResult<MarkdownImageContent?>(s_png), cancellationToken: cancelled.Token));
        await Assert.ThrowsAsync<IOException>(() => MarkdownHtml.ToPageAsync(
            "![a](https://example.com/a.png)", (_, _) => throw new IOException("unreadable")));
    }

    [Fact(DisplayName = "Giving images both at once and through a reader is refused, as is a style sheet that ends the style element, before anything is read")]
    public async Task ToPageAsync_RefusesBadOptions()
    {
        var asked = 0;
        ValueTask<MarkdownImageContent?> Read(Uri source, CancellationToken token)
        {
            asked++;
            return ValueTask.FromResult<MarkdownImageContent?>(null);
        }

        await Assert.ThrowsAsync<ArgumentException>(() => MarkdownHtml.ToPageAsync(
            "![a](https://example.com/a.png)", Read, htmlOptions: new MarkdownHtmlOptions { ImageContent = _ => null }));
        await Assert.ThrowsAsync<ArgumentException>(() => MarkdownHtml.ToFragmentAsync(
            "![a](https://example.com/a.png)", Read, htmlOptions: new MarkdownHtmlOptions { ImageContent = _ => null }));
        await Assert.ThrowsAsync<ArgumentException>(() => MarkdownHtml.ToPageAsync(
            "![a](https://example.com/a.png)", Read, htmlOptions: new MarkdownHtmlOptions { StyleSheet = "</style><script>" }));
        Assert.Equal(0, asked);
    }

    private static void InterlockedMax(ref int target, int value)
    {
        var current = Volatile.Read(ref target);
        while (value > current)
        {
            var seen = Interlocked.CompareExchange(ref target, value, current);
            if (seen == current)
            {
                return;
            }
            current = seen;
        }
    }
}
