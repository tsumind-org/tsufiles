// The output format under the slices' names: switched off under Donut toolbar → Appearance, the names stand alone in
// their slices.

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
    private static byte[] Render(DonutItem[] items, bool captions)
    {
        TestServices.EnsureInitialized();
        Motion.Configure(true, () => false);
        var donut = new DonutMenu { Items = items, CenterTitle = "Images", ShowCaptions = captions };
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
