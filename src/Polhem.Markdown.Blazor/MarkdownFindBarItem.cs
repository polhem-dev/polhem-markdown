namespace Polhem.Markdown.Blazor;

/// <summary>
/// A part of the editor's find bar that has a label, for <see cref="MarkdownEditor.FindBarLabels"/>. The members are
/// those of the Avalonia package's enumeration, which also labels the find bar of its viewer.
/// </summary>
public enum MarkdownFindBarItem
{
    /// <summary>The text box, whose placeholder and accessible name are the label.</summary>
    Field,

    /// <summary>The button that makes the find match case.</summary>
    MatchCase,

    /// <summary>The button that goes to the previous match.</summary>
    Previous,

    /// <summary>The button that goes to the next match.</summary>
    Next,

    /// <summary>The button that closes the find bar.</summary>
    Close,

    /// <summary>The button that makes the find match whole words only.</summary>
    WholeWord,

    /// <summary>The button that makes the find text a regular expression.</summary>
    RegularExpression,

    /// <summary>The text box of the replacement, whose placeholder and accessible name are the label.</summary>
    ReplaceField,

    /// <summary>The button that replaces the current match.</summary>
    Replace,

    /// <summary>The button that replaces every match.</summary>
    ReplaceAll,
}
