// The output format under the slices' names: switched off under Donut toolbar → Appearance, the names stand alone in
// their slices, a group drops "Group of N" and keeps its chevron, and both page previews and the donut when it opens
// follow it.

using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using TsuFiles.App.Controls;
using TsuFiles.App.Services;
using TsuFiles.App.ViewModels;
using TsuFiles.App.ViewModels.Pages;
using TsuFiles.App.Views;
using TsuFiles.App.Views.Pages;
using TsuFiles.Core.Localization;
using TsuFiles.Core.Settings;

namespace TsuFiles.App.Tests;

public class DonutCaptionTests
{
    private static byte[] Render(DonutItem[] items, bool captions, bool reserveSubRing = false)
    {
        TestServices.EnsureInitialized();
        Motion.Configure(true, () => false);
        var donut = new DonutMenu { Items = items, CenterTitle = "Images", ShowCaptions = captions, ReserveSubRing = reserveSubRing };
        var window = new Window { Content = donut, SizeToContent = SizeToContent.WidthAndHeight };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        try
        {
            var size = new PixelSize((int)donut.Bounds.Width, (int)donut.Bounds.Height);
            using var image = new Avalonia.Media.Imaging.RenderTargetBitmap(size);
            image.Render(donut);
            var pixels = new byte[size.Width * size.Height * 4];
            var pin = System.Runtime.InteropServices.GCHandle.Alloc(pixels, System.Runtime.InteropServices.GCHandleType.Pinned);
            try { image.CopyPixels(new PixelRect(size), pin.AddrOfPinnedObject(), pixels.Length, size.Width * 4); }
            finally { pin.Free(); }
            return pixels;
        }
        finally
        {
            window.Close();
        }
    }

    private static DonutItem[] Slices(params DonutItem[] extra) =>
        [.. new[] { "PNG", "JPG", "WEBP", "PDF" }.Select(label => new DonutItem { Id = label, Label = label, Caption = label }), .. extra];

    [AvaloniaFact]
    public void Switched_off_the_format_under_a_name_is_not_drawn()
    {
        var items = Slices(new DonutItem { Id = "trace", Label = "Trace", Caption = "SVG" });
        Assert.NotEqual(Render(items, captions: true), Render(items, captions: false));
    }

    [AvaloniaFact]
    public void Switched_off_a_slice_is_drawn_as_if_it_had_no_caption()
    {
        // A preset that makes a format, and one that keeps the dropped file's own. Pixel for pixel: the line is gone
        // and the name stands in the middle of its slice, where a name without a caption does.
        DonutItem[] captioned =
        [
            new() { Id = "half", Label = "Half size", Caption = "JPG" }, new() { Id = "same", Label = "Rotate", Caption = "PNG" },
            new() { Id = "trace", Label = "Trace", Caption = "SVG" },
        ];
        DonutItem[] bare = [.. captioned.Select(item => new DonutItem { Id = item.Id, Label = item.Label })];

        Assert.NotEqual(Render(captioned, captions: true), Render(captioned, captions: false));
        Assert.Equal(Render(bare, captions: true), Render(captioned, captions: false));
    }

    [AvaloniaFact]
    public void Switched_off_a_group_loses_its_caption_and_keeps_its_chevron()
    {
        // Captions only on slices named after their format (hidden anyway) and on the group, the fifth slice.
        var items = Slices(new DonutItem { Id = "rotate", Label = "Rotate", Caption = "Group of 3", Children = [] });
        var on = Render(items, captions: true);
        var off = Render(items, captions: false);
        Assert.NotEqual(on, off); // "Group of 3" is gone

        // The chevron's tip, 7 px in from the outer edge in the middle of the group's slice, is the same either way,
        // and isn't there without a group, on a donut of the same size.
        var side = (int)Math.Ceiling(DonutMenu.SideFor(150, subRing: true));
        var tip = DonutGeometry.PointAt(new Point(side / 2.0, side / 2.0), 150 - 7, DonutGeometry.MidAngle(4, 5));
        var at = ((int)tip.Y * side + (int)tip.X) * 4;
        Assert.Equal(on[at..(at + 4)], off[at..(at + 4)]);
        Assert.NotEqual(on[at..(at + 4)], Render(Slices(new DonutItem { Id = "rotate", Label = "Rotate" }), captions: false, reserveSubRing: true)[at..(at + 4)]);
    }

    [AvaloniaFact]
    public void A_folder_slice_keeps_its_move_or_copy()
    {
        // Two slices named after one folder: without this line they look the same, and one takes the files away.
        DonutItem[] items =
        [
            new() { Id = "move", Label = "Projects", Caption = "Move to folder", KeepsCaption = true },
            new() { Id = "copy", Label = "Projects", Caption = "Copy to folder", KeepsCaption = true },
        ];

        Assert.Equal(Render(items, captions: true), Render(items, captions: false));
    }

    [AvaloniaFact]
    public void Two_slices_of_one_name_keep_what_tells_them_apart()
    {
        DonutItem[] items =
        [
            new() { Id = "rotate-left", Label = "Rotate left", Caption = "PNG" }, new() { Id = "pdf-rotate-left", Label = "Rotate left", Caption = "PDF" },
        ];

        Assert.Equal(Render(items, captions: true), Render(items, captions: false));
    }

    [AvaloniaFact]
    public void Switching_it_repaints_a_donut_already_on_screen()
    {
        TestServices.EnsureInitialized();
        Motion.Configure(true, () => false);
        var donut = new DonutMenu { Items = Slices(new DonutItem { Id = "half", Label = "Half size", Caption = "JPG" }), CenterTitle = "Images" };
        var window = new Window { Content = donut, SizeToContent = SizeToContent.WidthAndHeight };
        window.Show();
        RenderTests.Pump();
        try
        {
            var before = Frame(window);

            donut.ShowCaptions = false;
            RenderTests.Pump();

            Assert.NotEqual(before, Frame(window));
        }
        finally
        {
            window.Close();
        }

        static byte[] Frame(Window window)
        {
            using var frame = window.CaptureRenderedFrame()!;
            using var png = new MemoryStream();
            frame.Save(png, new Avalonia.Media.Imaging.PngBitmapEncoderOptions());
            return png.ToArray();
        }
    }

}

// With the switch off, a name another slice also has keeps its caption: among the slices it is drawn with. The
// outgoing face of a flip is drawn after the incoming one has taken its place, and a group's ring has its own names.
[Collection("Motion")]
public class DonutCaptionAmongTests
{
    private const int Side = 640;

    /// <summary>
    /// The donut open on <paramref name="items"/>, <paramref name="step"/> done, drawn as it is shown then.
    /// </summary>
    private static byte[] Render(DonutItem[] items, bool captions, Action<DonutMenu> step)
    {
        TestServices.EnsureInitialized();
        Motion.Configure(false, () => false);
        var donut = new DonutMenu { Items = items, ShowCaptions = captions, OuterRadius = 150, ReserveSubRing = true };
        var window = new Window { Content = donut, Width = Side, Height = Side };
        window.Show();
        try
        {
            Dispatcher.UIThread.RunJobs();
            for (var i = 0; i < 60; i++)
                donut.Advance(1 / 60.0);
            RenderTests.Pump();
            // Stepped by hand from here: the dispatcher's own clock would draw each donut a different frame.
            step(donut);
            using var image = new Avalonia.Media.Imaging.RenderTargetBitmap(new PixelSize(Side, Side));
            image.Render(donut);
            var pixels = new byte[Side * Side * 4];
            var pin = System.Runtime.InteropServices.GCHandle.Alloc(pixels, System.Runtime.InteropServices.GCHandleType.Pinned);
            try { image.CopyPixels(new PixelRect(0, 0, Side, Side), pin.AddrOfPinnedObject(), pixels.Length, Side * 4); }
            finally { pin.Free(); }
            return pixels;
        }
        finally
        {
            window.Close();
            Motion.Configure(true, () => false);
        }
    }

    /// <summary>A flip to <paramref name="back"/> a few frames in, while the outgoing face is still turning.</summary>
    private static Action<DonutMenu> FlippingTo(DonutItem[] back) => donut =>
    {
        donut.CanFlip = true;
        donut.FaceSwapping += (_, _) => donut.Items = back;
        Assert.True(donut.Flip());
        for (var i = 0; i < 2; i++)
            donut.Advance(1 / 60.0);
        Assert.True(donut.HasOldFace);
    };

    private static DonutItem Slice(string label, string? caption = null) => new() { Id = label + caption, Label = label, Caption = caption };

    private static DonutItem[] Bare(DonutItem[] items, params string[] labels) =>
        [.. items.Select(item => labels.Contains(item.Label) ? Slice(item.Label) : item)];

    [AvaloniaFact]
    public void The_outgoing_face_of_a_flip_keeps_the_captions_its_own_names_need()
    {
        // Two slices of one name on the face turning away, and none on the face turning in.
        DonutItem[] front = [Slice("Rotate left", "PNG"), Slice("Rotate left", "PDF"), Slice("Blur", "JPG"), Slice("Sharpen", "WEBP")];
        DonutItem[] back = [Slice("Trace"), Slice("Half size"), Slice("Grey"), Slice("Crop")];

        Assert.Equal(Render(Bare(front, "Blur", "Sharpen"), captions: true, FlippingTo(back)),
            Render(front, captions: false, FlippingTo(back)));
    }

    [AvaloniaFact]
    public void The_outgoing_face_of_a_flip_drops_a_caption_only_the_incoming_face_would_need()
    {
        // "Blur" on both faces, once on each: neither needs its caption.
        DonutItem[] front = [Slice("Blur", "JPG"), Slice("Sharpen", "WEBP"), Slice("Trace", "SVG"), Slice("Half size", "JPG")];
        DonutItem[] back = [Slice("Blur"), Slice("Grey"), Slice("Crop"), Slice("Rotate")];

        Assert.Equal(Render(Bare(front, "Blur", "Sharpen", "Trace", "Half size"), captions: true, FlippingTo(back)),
            Render(front, captions: false, FlippingTo(back)));
    }

    [AvaloniaFact]
    public void A_groups_ring_keeps_the_captions_its_own_names_need()
    {
        // In the ring two of one name, and one named like a slice of the donut: only the two keep their captions.
        static DonutItem[] Donut(params DonutItem[] children) =>
            [Slice("Blur"), Slice("Sharpen"), new() { Id = "group", Label = "More", Children = children }, Slice("Crop")];
        static void Opened(DonutMenu donut)
        {
            var center = new Point(donut.Bounds.Width / 2, donut.Bounds.Height / 2);
            var onGroup = DonutGeometry.PointAt(center, donut.OuterRadius * 0.6, DonutGeometry.MidAngle(2, 4));
            donut.SetExternalHit(donut.HitTest(onGroup), onGroup);
            donut.ExpandPendingGroup();
            for (var i = 0; i < 60; i++)
                donut.Advance(1 / 60.0);
            Assert.Equal(DonutHitKind.SubSegment, donut.HitTest(donut.SubSliceCenter(2, 1)).Kind);
        }

        Assert.Equal(Render(Donut(Slice("Rotate left", "PNG"), Slice("Rotate left", "PDF"), Slice("Blur")), captions: true, Opened),
            Render(Donut(Slice("Rotate left", "PNG"), Slice("Rotate left", "PDF"), Slice("Blur", "JPG")), captions: false, Opened));
    }
}
