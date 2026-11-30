using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using static Polhem.Markdown.Avalonia.UnitTests.ViewerHost;

namespace Polhem.Markdown.Avalonia.UnitTests;

/// <summary>The box of a task list item, which must be seen against the background in both themes.</summary>
[Collection(HeadlessCollection.Name)]
public class TaskBoxContrastTests(HeadlessSession session)
{
    [Theory(DisplayName = "An unchecked task box's border stands out from the background by at least 3:1 in both themes")]
    [InlineData("Light")]
    [InlineData("Dark")]
    public Task Render_UncheckedTaskBox_HasContrast(string theme) => session.RunAsync(() =>
    {
        var (window, viewer) = Show("- [ ] open");
        window.RequestedThemeVariant = theme == "Dark" ? ThemeVariant.Dark : ThemeVariant.Light;
        Dispatcher.UIThread.RunJobs();

        var box = Descendants<CheckBox>(viewer).Single();
        var background = PixelAt(window, box, new Point(box.Bounds.Width / 2, box.Bounds.Height / 2));
        var border = Enumerable.Range(0, (int)box.Bounds.Height)
            .Select(y => PixelAt(window, box, new Point(0.5, y + 0.5)))
            .MaxBy(pixel => Contrast(pixel, background));

        Assert.True(Contrast(border, background) >= 3, $"{theme}: border {border} on {background} is {Contrast(border, background):F2}:1.");
    });

    /// <summary>The WCAG contrast ratio of two colours.</summary>
    private static double Contrast(Color a, Color b)
    {
        var (lighter, darker) = (Luminance(a), Luminance(b)) is var (x, y) && x > y ? (x, y) : (y, x);
        return (lighter + 0.05) / (darker + 0.05);
    }

    private static double Luminance(Color colour) =>
        0.2126 * Linear(colour.R) + 0.7152 * Linear(colour.G) + 0.0722 * Linear(colour.B);

    private static double Linear(byte channel)
    {
        var value = channel / 255.0;
        return value <= 0.04045 ? value / 12.92 : Math.Pow((value + 0.055) / 1.055, 2.4);
    }
}
