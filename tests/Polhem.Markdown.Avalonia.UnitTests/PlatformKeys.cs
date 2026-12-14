using Avalonia;
using Avalonia.Input;
using Avalonia.Input.Platform;

namespace Polhem.Markdown.Avalonia.UnitTests;

/// <summary>
/// Gives the headless platform's key settings another command modifier, as Avalonia.Browser gives a Mac's keys to a page
/// while AvaloniaEdit, which reads the operating system, keeps the other.
/// </summary>
internal sealed class PlatformKeys : IDisposable
{
    private readonly PlatformHotkeyConfiguration _keys;
    private readonly KeyModifiers _command;
    private readonly List<KeyGesture>[] _gestures;

    private PlatformKeys(PlatformHotkeyConfiguration keys)
    {
        _keys = keys;
        _command = keys.CommandModifiers;
        _gestures = [keys.SelectAll, keys.Undo, keys.Redo, keys.Copy, keys.Cut, keys.Paste];
    }

    /// <summary>
    /// Makes <paramref name="command"/> the platform's command modifier, with the text keys it takes, until the returned
    /// object is disposed.
    /// </summary>
    public static IDisposable Use(KeyModifiers command)
    {
        var keys = Application.Current!.PlatformSettings!.HotkeyConfiguration;
        var used = new PlatformKeys(keys);
        keys.CommandModifiers = command;
        keys.SelectAll = [new KeyGesture(Key.A, command)];
        keys.Undo = [new KeyGesture(Key.Z, command)];
        keys.Redo = [new KeyGesture(Key.Y, command), new KeyGesture(Key.Z, command | KeyModifiers.Shift)];
        keys.Copy = [new KeyGesture(Key.C, command), new KeyGesture(Key.Insert, KeyModifiers.Control)];
        keys.Cut = [new KeyGesture(Key.X, command)];
        keys.Paste = [new KeyGesture(Key.V, command), new KeyGesture(Key.Insert, KeyModifiers.Shift)];
        return used;
    }

    public void Dispose()
    {
        _keys.CommandModifiers = _command;
        (_keys.SelectAll, _keys.Undo, _keys.Redo, _keys.Copy, _keys.Cut, _keys.Paste) =
            (_gestures[0], _gestures[1], _gestures[2], _gestures[3], _gestures[4], _gestures[5]);
    }
}
