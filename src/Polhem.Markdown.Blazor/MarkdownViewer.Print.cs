namespace Polhem.Markdown.Blazor;

// Printing the viewer, which is also how a user saves it as PDF (polhem-dev/polhem-markdown#189). The stylesheet's print
// rules lay the text out for paper; the script module leaves out the rest of the page.
public partial class MarkdownViewer
{
    /// <summary>
    /// Opens the browser's print dialog for the viewer's text alone, without the rest of the host's page. From the same
    /// dialog the user can save it as PDF.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The browser prints the viewer as it is on the page, in the page's fonts and with the host's styles, including the
    /// host's own <c>@media print</c> rules. While it prints, everything around the viewer is left out, and the elements
    /// that hold it lose their height, padding and scrolling, so a viewer in a box that scrolls prints on as many pages as
    /// its text needs. The page is back as it was once the browser reports the print is over.
    /// </para>
    /// <para>
    /// The package's stylesheet leaves out the buttons on code and tables, wraps code and tables to the paper's width,
    /// and avoids breaking a page inside a code block, a diagram, a formula, a table row or an image. Those rules apply to
    /// any print of a page with a viewer on it, from the browser's own menu as well. Images that load lazily are loaded
    /// first, so the ones never scrolled to are printed too; one that has not loaded after a few seconds is not waited
    /// for.
    /// </para>
    /// <para>
    /// The browser's dialog always opens: a page cannot print without it or choose its printer, paper and margins. Colors
    /// are the page's, and most browsers leave out backgrounds unless the user asks for them, so a host whose theme is
    /// dark gives the viewer light colors in its own <c>@media print</c> rules. The task completes once the dialog is
    /// asked for, not when it closes; the browser does not say whether anything was printed.
    /// </para>
    /// </remarks>
    /// <returns>
    /// Whether the dialog was asked for: <see langword="false"/> when the viewer is rendered statically, has left the page,
    /// or the script module could not load.
    /// </returns>
    public async Task<bool> PrintAsync() =>
        RendererInfo.IsInteractive && await GuardAsync(module => Void(module, "print"), fallback: false);
}
