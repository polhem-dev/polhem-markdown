using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Threading;
using static Polhem.Markdown.Avalonia.UnitTests.ViewerHost;

namespace Polhem.Markdown.Avalonia.UnitTests;

/// <summary>Front matter shown at the top of the text (polhem-dev/polhem-markdown#195).</summary>
[Collection(HeadlessCollection.Name)]
public class FrontMatterTests(HeadlessSession session)
{
    private const string Post = "---\ntitle: An order\ndate: 2024-05-01\nauthor: Jane\ntags: [a, b]\nhome: https://example.com/\nmap:\n  k: order\n---\n# The order\n\nText.";

    private static MarkdownOptions ShowFrontMatter() => new() { ShowFrontMatter = true };

    private static IEnumerable<string> Texts(Control root) =>
        Descendants<MarkdownTextBlock>(root).Select(text => text.Inlines!.Text ?? "");

    [Fact(DisplayName = "Front matter is one group at the top: the title, the byline and tags, and the other fields behind More")]
    public Task Render_Shown() => session.RunAsync(() =>
    {
        var (_, viewer) = Show(Post, ShowFrontMatter());

        var block = Assert.IsType<Border>(Blocks(viewer).First());
        Assert.Equal(AutomationControlType.Group, AutomationProperties.GetControlTypeOverride(block));
        Assert.Equal(["An order", "2024-05-01 · Jane", "a", "b", "home", "https://example.com/", "map", "k: order"], Texts(block));
        var more = Assert.Single(Descendants<Expander>(block));
        Assert.False(more.IsExpanded);
        Assert.Equal("More", Assert.IsType<TextBlock>(more.Header).Text);
        var title = Descendants<MarkdownTextBlock>(block).First();
        Assert.Equal(viewer.GetValue(global::Avalonia.Controls.Documents.TextElement.FontSizeProperty) * 1.5, title.FontSize);
    });

    [Fact(DisplayName = "The label of More is a property, and the reader's choice to open it outlasts a new text")]
    public Task More_LabelAndState() => session.RunAsync(() =>
    {
        var (_, viewer) = Show(Post, ShowFrontMatter());
        viewer.FrontMatterMoreLabel = "更多";
        Dispatcher.UIThread.RunJobs();
        var more = Descendants<Expander>(viewer).Single();
        Assert.Equal("更多", ((TextBlock)more.Header!).Text);

        more.IsExpanded = true;
        viewer.Markdown = Post.Replace("Jane", "John", StringComparison.Ordinal);
        Dispatcher.UIThread.RunJobs();

        Assert.True(Descendants<Expander>(viewer).Single().IsExpanded);
    });

    [Fact(DisplayName = "The title is not a heading of the text, and find passes over the front matter")]
    public Task Title_NotHeadingNorFound() => session.RunAsync(() =>
    {
        var (_, viewer) = Show(Post, ShowFrontMatter());

        Assert.Equal(["The order"], viewer.Headings.Select(heading => heading.Text));
        Assert.Equal(1, viewer.Find("order"));
    });

    [Fact(DisplayName = "A value that is an allowed address is a link that opens like the text's links")]
    public Task Value_IsLink() => session.RunAsync(() =>
    {
        var (_, viewer) = Show(Post, ShowFrontMatter());
        var opened = new List<Uri>();
        viewer.LinkActivated += (_, e) =>
        {
            opened.Add(e.Uri);
            e.Handled = true;
        };
        var block = Blocks(viewer).First();
        Descendants<Expander>(block).Single().IsExpanded = true;
        Dispatcher.UIThread.RunJobs();

        var link = Assert.Single(Peers(block), peer => peer.GetAutomationControlType() == AutomationControlType.Hyperlink);
        ((global::Avalonia.Automation.Provider.IInvokeProvider)link.GetProvider<global::Avalonia.Automation.Provider.IInvokeProvider>()!).Invoke();

        Assert.Equal([new Uri("https://example.com/")], opened);
    });

    [Fact(DisplayName = "With the option off nothing of the front matter shows, YAML or TOML")]
    public Task Render_Hidden() => session.RunAsync(() =>
    {
        var (_, yaml) = Show(Post);
        var (_, toml) = Show("+++\ntitle = 'x'\n+++\nText.");

        Assert.Equal(["The order", "Text."], Texts(yaml));
        Assert.Equal(["Text."], Texts(toml));
    });

    [Fact(DisplayName = "Front matter that cannot be read shows as a code block of its source")]
    public Task Render_Malformed_IsCode() => session.RunAsync(() =>
    {
        var (_, viewer) = Show("---\njust a line\n---\nText.", ShowFrontMatter());

        Assert.IsType<CodeBlockView>(Blocks(viewer).First());
    });

    private static IEnumerable<AutomationPeer> Peers(Control root)
    {
        var stack = new Stack<AutomationPeer>([ControlAutomationPeer.CreatePeerForElement(root)]);
        while (stack.Count > 0)
        {
            var peer = stack.Pop();
            yield return peer;
            foreach (var child in peer.GetChildren())
            {
                stack.Push(child);
            }
        }
    }
}
