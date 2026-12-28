// The live donut's keyboard, clicks and place on screen.

using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using TsuFiles.App.Controls;
using TsuFiles.App.Services;

namespace TsuFiles.App.Tests;

[Collection("Motion")]
public class DonutInputTests
{
    private static DonutItem Item(string label, bool enabled = true) => new() { Id = label, Label = label, IsEnabled = enabled };

    private static (DonutMenu Donut, Window Window) Open(params DonutItem[] items)
    {
        TestServices.EnsureInitialized("en");
        var donut = new DonutMenu { Items = items };
        var window = new Window { Content = donut, SizeToContent = SizeToContent.WidthAndHeight };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        return (donut, window);
    }

    private static Point Center(DonutMenu donut) => new(donut.Bounds.Width / 2, donut.Bounds.Height / 2);

    private static Point OnSlice(DonutMenu donut, int index) =>
        DonutGeometry.PointAt(Center(donut), donut.OuterRadius * 0.6, DonutGeometry.MidAngle(index, donut.Items!.Count));

    [AvaloniaFact]
    public void The_keyboard_moves_and_converts_and_leaves_escape_to_the_window()
    {
        var (donut, window) = Open(Item("PDF"), Item("Word", enabled: false), Item("Excel"));
        var invoked = new List<int>();
        donut.SegmentInvoked += (_, i) => invoked.Add(i);

        Assert.False(donut.HandleKey(Key.Enter)); // nothing chosen yet
        Assert.True(donut.HandleKey(Key.Right)); // nothing active: the first slice
        Assert.Equal(0, donut.ActiveIndex);
        donut.HandleKey(Key.Left); // wraps around
        Assert.Equal(2, donut.ActiveIndex);
        donut.HandleKey(Key.Enter);
        Assert.Equal([2], invoked);

        donut.HandleKey(Key.Up);
        Assert.Equal(1, donut.ActiveIndex);
        Assert.True(donut.HandleKey(Key.Space)); // a greyed-out slice converts nothing
        Assert.Equal([2], invoked);

        Assert.False(donut.HandleKey(Key.Escape));
        Assert.False(donut.HandleKey(Key.Tab));
        Assert.Equal(1, donut.ActiveIndex);
        window.Close();
    }

    [AvaloniaFact]
    public void A_mouse_nudge_keeps_what_the_keyboard_chose_a_real_move_takes_over()
    {
        var (donut, window) = Open(Item("PDF"), Item("Word"), Item("Excel"));
        var c = Center(donut);
        window.MouseMove(c); // opened at the cursor: it rests in the hole
        donut.HandleKey(Key.Right);

        window.MouseMove(new Point(c.X + 2, c.Y + 1)); // a nudge, or Windows re-sending the position
        Assert.Equal(0, donut.ActiveIndex);

        window.MouseMove(OnSlice(donut, 2)); // moved on purpose: the mouse leads again
        Assert.Equal(2, donut.ActiveIndex);
        window.Close();
    }

    [AvaloniaFact]
    public void Opened_again_the_donut_follows_the_mouse_at_once_after_the_keyboard_was_used_last_time()
    {
        var (donut, window) = Open(Item("PDF"), Item("Word"), Item("Excel"));
        var first = OnSlice(donut, 0);
        window.MouseMove(first);
        donut.HandleKey(Key.Right); // the keyboard took over last time, with the mouse resting on the first slice

        donut.Items = [.. donut.Items!]; // opened again for new files: the window is reused
        window.MouseMove(new Point(first.X + 2, first.Y)); // a small move near where the hold was
        Assert.Equal(0, donut.ActiveIndex); // followed, not swallowed by last time's hold
        window.Close();
    }

    [AvaloniaFact]
    public void A_drag_lights_up_the_slice_under_it_and_only_enabled_slices_take_a_drop()
    {
        var (donut, window) = Open(Item("PDF"), Item("Word", enabled: false), Item("Excel"));

        donut.SetExternalHit(donut.HitTest(OnSlice(donut, 2)));
        Assert.Equal(2, donut.ActiveIndex);
        Assert.True(donut.Converts(donut.HitTest(OnSlice(donut, 2))));
        Assert.False(donut.Converts(donut.HitTest(OnSlice(donut, 1))));

        donut.SetExternalHit(donut.HitTest(Center(donut))); // the hole cancels
        Assert.True(donut.IsCenterHot);
        Assert.Equal(-1, donut.ActiveIndex);
        Assert.False(donut.Converts(donut.HitTest(Center(donut))));
        Assert.False(donut.Converts(donut.HitTest(new Point(1, 1))));
        window.Close();
    }

    [AvaloniaFact]
    public void A_click_on_a_greyed_out_slice_converts_nothing_and_one_in_the_hole_closes()
    {
        var (donut, window) = Open(Item("PDF"), Item("Word", enabled: false), Item("Excel"));
        var (invoked, closed) = (0, 0);
        donut.SegmentInvoked += (_, _) => invoked++;
        donut.CenterInvoked += (_, _) => closed++;

        foreach (var at in new[] { OnSlice(donut, 1), Center(donut) })
        {
            window.MouseDown(at, MouseButton.Left);
            window.MouseUp(at, MouseButton.Left);
        }

        Assert.Equal((0, 1), (invoked, closed));
        window.Close();
    }

    [Theory]
    [InlineData(5, 5)]           // top-left corner
    [InlineData(1915, 1075)]     // bottom-right corner
    [InlineData(960, 3)]         // top edge
    [InlineData(2500, 540)]      // second monitor's cursor reported on this one: still pulled in
    public void Near_a_screen_edge_the_donut_stays_on_screen(int x, int y)
    {
        var area = new PixelRect(0, 0, 1920, 1080);
        var side = (int)Math.Ceiling(DonutMenu.SideFor(150));

        var position = RadialController.WindowPosition(new PixelPoint(x, y), area, side);

        Assert.True(area.Contains(new PixelRect(position, new PixelSize(side, side))), $"{position}");
    }

    [Fact]
    public void Away_from_the_edges_the_donut_is_centred_on_the_cursor()
    {
        var side = (int)Math.Ceiling(DonutMenu.SideFor(150));
        var position = RadialController.WindowPosition(new PixelPoint(960, 540), new PixelRect(0, 0, 1920, 1080), side);
        Assert.Equal(new PixelPoint(960 - side / 2, 540 - side / 2), position);
    }

    [AvaloniaFact]
    public void New_items_during_a_click_on_the_live_donut_keep_the_click()
    {
        var (donut, window) = Open(Item("PNG"), Item("JPG"), Item("WEBP"));
        var invoked = new List<int>();
        donut.SegmentInvoked += (_, index) => invoked.Add(index);
        var slice = DonutGeometry.PointAt(Center(donut), donut.OuterRadius * 0.7, DonutGeometry.MidAngle(1, 3));

        window.MouseDown(slice, MouseButton.Left);
        donut.Items = [Item("PDF"), Item("TIFF"), Item("BMP")];
        Dispatcher.UIThread.RunJobs();
        window.MouseUp(slice, MouseButton.Left);

        Assert.Equal([1], invoked);
        window.Close();
    }

    [AvaloniaFact]
    public void Losing_the_capture_keeps_a_click_on_the_live_donut()
    {
        var (donut, window) = Open(Item("PNG"), Item("JPG"), Item("WEBP"));
        var invoked = new List<int>();
        donut.SegmentInvoked += (_, index) => invoked.Add(index);
        IPointer? pressed = null;
        window.AddHandler(InputElement.PointerPressedEvent, (_, e) => pressed = e.Pointer, RoutingStrategies.Tunnel, handledEventsToo: true);
        var slice = DonutGeometry.PointAt(Center(donut), donut.OuterRadius * 0.7, DonutGeometry.MidAngle(1, 3));

        window.MouseDown(slice, MouseButton.Left);
        pressed!.Capture(null);
        window.MouseUp(slice, MouseButton.Left);

        Assert.Equal([1], invoked);
        window.Close();
    }

    [AvaloniaFact]
    public void The_last_press_on_the_live_donut_takes_the_click()
    {
        var (donut, window) = Open(Item("PNG"), Item("JPG"), Item("WEBP"));
        var invoked = new List<int>();
        donut.SegmentInvoked += (_, index) => invoked.Add(index);
        var first = DonutGeometry.PointAt(Center(donut), donut.OuterRadius * 0.7, DonutGeometry.MidAngle(1, 3));
        var second = DonutGeometry.PointAt(Center(donut), donut.OuterRadius * 0.7, DonutGeometry.MidAngle(2, 3));

        window.MouseDown(first, MouseButton.Left);
        var finger = window.TouchBegin(second);
        window.TouchEnd(finger, second);
        window.MouseUp(first, MouseButton.Left);

        Assert.Equal([2], invoked);
        window.Close();
    }
}
