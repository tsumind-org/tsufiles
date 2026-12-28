// The donut from the keyboard (click mode: arrows move, Enter converts), and what a drag from outside lights up on it.

using Avalonia;
using Avalonia.Input;

namespace TsuFiles.App.Controls;

public sealed partial class DonutMenu
{
    /// <summary>Width and height of a donut of <paramref name="outerRadius"/>, its shadow and a popped-out slice included.</summary>
    public static double SideFor(double outerRadius) => 2 * (outerRadius + PopOut + 14);

    // Keyboard: set by a handled key until the mouse moves KeyboardJitter away from where it was then.
    private bool _keyboardHold;
    private Point? _keyAnchor;
    private Point? _lastPointer;
    private const double KeyboardJitter = 6;

    /// <summary>
    /// Keyboard (click mode): arrows move around the donut, Enter or Space converts. Returns false for keys left to the
    /// window (Esc closes the donut).
    /// </summary>
    public bool HandleKey(Key key)
    {
        if (!HandleKeyCore(key))
            return false;
        // The keyboard has the donut now: the mouse resting where it was (or nudged a pixel, or Windows re-sending its
        // position) doesn't take it back; moving it on purpose does.
        _keyboardHold = true;
        _keyAnchor = _lastPointer;
        return true;
    }

    private bool HandleKeyCore(Key key)
    {
        if (_progressMode || Count == 0)
            return false;
        var current = ActiveIndex;
        switch (key)
        {
            case Key.Enter or Key.Space when current >= 0:
                if (Items![current].IsEnabled)
                    SegmentInvoked?.Invoke(this, current);
                return true;
            case Key.Right or Key.Down:
                SetHover((current + 1) % Count);
                return true;
            case Key.Left or Key.Up:
                SetHover(current < 0 ? Count - 1 : (current - 1 + Count) % Count);
                return true;
            default:
                return false;
        }
    }

    /// <summary>
    /// True when dropping or clicking at <paramref name="hit"/> converts: an enabled slice. Elsewhere the drag shows
    /// "no drop".
    /// </summary>
    public bool Converts(DonutHit hit) =>
        hit.Kind == DonutHitKind.Segment && hit.Index >= 0 && hit.Index < Count && Items![hit.Index].IsEnabled;

    /// <summary>Highlights what a drag is over from outside: a slice, or the hole.</summary>
    public void SetExternalHit(DonutHit hit) =>
        SetExternalHighlight(hit.Kind == DonutHitKind.Segment ? hit.Index : -1, hit.Kind == DonutHitKind.Center);
}
