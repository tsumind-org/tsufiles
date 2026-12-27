// Files dragged out of a web browser, as Avalonia hands them to TsuFiles: a Chrome picture (a Windows virtual file with
// its address), Firefox's temporary copy, a Linux link. They reach the donut and the drop zone as placeholders named
// like the files, and a drop on a slice saves and converts them into the folder Settings › General names.

using System.Reflection;
using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Avalonia.VisualTree;
using TsuFiles.App.Controls;
using TsuFiles.App.Services;
using TsuFiles.App.ViewModels;
using TsuFiles.App.Views;
using TsuFiles.App.Views.Pages;
using TsuFiles.Core.Conversion;
using TsuFiles.Core.Settings;
using TsuFiles.Core.Web;

namespace TsuFiles.App.Tests;

public class BrowserDropTests
{
    /// <summary>A 1×1 PNG.</summary>
    private static readonly byte[] Png = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==");

    /// <summary>
    /// What Avalonia gives for a Windows virtual file: a storage file with no local path (with <c>local</c>, a file on
    /// disk). Avalonia's storage interfaces can't be implemented by hand, so a proxy answers for one.
    /// </summary>
    public class VirtualFile : DispatchProxy
    {
        private string _name = "";
        private byte[] _contents = [];
        private string? _local;

        public bool Disposed { get; private set; }

        public IStorageFile Item { get; private set; } = null!;

        public static VirtualFile Create(string name, byte[] contents, string? local = null)
        {
            var item = DispatchProxy.Create<IStorageFile, VirtualFile>();
            var file = (VirtualFile)(object)item;
            (file._name, file._contents, file._local, file.Item) = (name, contents, local, item);
            return file;
        }

        protected override object? Invoke(MethodInfo? method, object?[]? args) => method?.Name switch
        {
            "get_Name" => _name,
            "get_Path" => _local is null ? new Uri($"virtual-file:///{Uri.EscapeDataString(_name)}") : new Uri(_local),
            "get_CanBookmark" => false,
            "OpenReadAsync" => Task.FromResult<Stream>(new MemoryStream(_contents, writable: false)),
            "GetBasicPropertiesAsync" => Task.FromResult(new StorageItemProperties((ulong)_contents.Length)),
            "Dispose" => Dispose(),
            _ => throw new NotSupportedException(method?.Name),
        };

        private object? Dispose()
        {
            Disposed = true;
            return null;
        }
    }

    private static DataTransferItem Platform(string format, string text, bool utf16 = true) =>
        DataTransferItem.Create(DataFormat.CreateBytesPlatformFormat(format), (utf16 ? Encoding.Unicode : Encoding.UTF8).GetBytes(text + "\0"));

    /// <summary>Chrome or Edge on Windows dragging a picture: its bytes as a virtual file, plus where it came from.</summary>
    private static DataTransfer ChromePicture(VirtualFile file)
    {
        var data = new DataTransfer();
        data.Add(DataTransferItem.CreateFile(file.Item));
        data.Add(Platform(BrowserDragFormats.UniformResourceLocatorW, "https://example.com/gallery/cat.png"));
        data.Add(Platform(BrowserDragFormats.MozUrl, "https://example.com/gallery/cat.png\nA cat"));
        data.Add(DataTransferItem.Create(DataFormat.CreateBytesPlatformFormat(BrowserDragFormats.FileGroupDescriptorW),
            BrowserDragFormats.BuildFileGroupDescriptor([new FileDescriptor(file.Item.Name, Png.Length, false)])));
        return data;
    }

    private static void Pump()
    {
        for (var i = 0; i < 20; i++)
        {
            Dispatcher.UIThread.RunJobs();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        }
    }

    private static ConversionJob WaitFor(JobViewModel vm)
    {
        var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(60);
        while (vm.Job.State is JobState.Queued or JobState.Running && DateTime.UtcNow < deadline)
        {
            Dispatcher.UIThread.RunJobs();
            Thread.Sleep(20);
        }
        Pump();
        return vm.Job;
    }

    private static string UseFolder(UserDataStore store, bool saveOnlyConverted)
    {
        var folder = Path.Combine(Path.GetTempPath(), "tsufiles-app-tests", "downloads-" + Guid.NewGuid().ToString("N")[..8]);
        Directory.CreateDirectory(folder);
        store.Settings.BrowserDrops.Folder = folder;
        store.Settings.BrowserDrops.SaveOnlyConverted = saveOnlyConverted;
        return folder;
    }

    private static void Reset(UserDataStore store, string folder)
    {
        store.Settings.BrowserDrops.Folder = "";
        store.Settings.BrowserDrops.SaveOnlyConverted = false;
        try { Directory.Delete(folder, recursive: true); } catch (IOException) { }
    }

    [AvaloniaFact]
    public void A_picture_dragged_from_Chrome_is_offered_as_a_file_named_like_it()
    {
        TestServices.EnsureInitialized("en");
        var file = VirtualFile.Create("cat.png", Png);
        using var data = ChromePicture(file);

        Assert.True(DraggedFiles.Offered(data));
        var dragged = DraggedFiles.Read(data, forDrop: true);

        Assert.NotNull(dragged.Web);
        Assert.Equal("cat.png", Path.GetFileName(Assert.Single(dragged.Files)));
        Assert.False(File.Exists(dragged.Files[0]));
        dragged.Web.Dispose();
        Assert.True(file.Disposed); // the source app learns the transfer is over
    }

    [AvaloniaFact]
    public void Links_to_pages_and_text_selections_bring_nothing_but_links_to_files_do()
    {
        TestServices.EnsureInitialized("en");

        using var page = new DataTransfer();
        page.Add(Platform(BrowserDragFormats.UniformResourceLocatorW, "https://example.com/news/today"));
        page.Add(DataTransferItem.CreateText("https://example.com/news/today"));
        Assert.Same(DraggedItems.None, DraggedFiles.Read(page, forDrop: true));

        using var selection = new DataTransfer();
        selection.Add(DataTransferItem.CreateText("Read the report at https://example.com/report.pdf"));
        selection.Add(Platform(BrowserDragFormats.WindowsHtml, "<p>Read the <a href=\"https://example.com/report.pdf\">report</a></p>", utf16: false));
        Assert.Same(DraggedItems.None, DraggedFiles.Read(selection, forDrop: true));

        // Firefox or Chrome on Linux: the link's address and title, in UTF-8.
        using var linux = new DataTransfer();
        linux.Add(Platform(BrowserDragFormats.NetscapeUrl, "https://example.com/files/report.pdf\nQ3 report", utf16: false));
        var dragged = DraggedFiles.Read(linux, forDrop: true);
        Assert.Equal("report.pdf", Path.GetFileName(Assert.Single(dragged.Files)));
        dragged.Web!.Dispose();
    }

    [AvaloniaFact]
    public void Firefox_temporary_copies_count_as_browser_files_but_files_on_disk_stay_local()
    {
        TestServices.EnsureInitialized("en");
        var temp = Path.Combine(Path.GetTempPath(), "tsufiles-app-tests", "moz-" + Guid.NewGuid().ToString("N")[..6], "dog.png");
        Directory.CreateDirectory(Path.GetDirectoryName(temp)!);
        File.WriteAllBytes(temp, Png);
        try
        {
            using var firefox = new DataTransfer();
            firefox.Add(DataTransferItem.CreateFile(StorageItem(temp)));
            firefox.Add(Platform(BrowserDragFormats.MozUrl, "https://example.com/dog.png\nDog"));
            var dragged = DraggedFiles.Read(firefox, forDrop: true);
            Assert.NotNull(dragged.Web);
            Assert.Equal("dog.png", Path.GetFileName(Assert.Single(dragged.Files)));
            Assert.NotEqual(temp, dragged.Files[0]);
            dragged.Web.Dispose();

            // The same file dragged from the file manager (no address): an ordinary local file.
            using var explorer = new DataTransfer();
            explorer.Add(DataTransferItem.CreateFile(StorageItem(temp)));
            var local = DraggedFiles.Read(explorer, forDrop: true);
            Assert.Null(local.Web);
            Assert.Equal([temp], local.Files);
        }
        finally
        {
            File.Delete(temp);
        }
    }

    [AvaloniaFact]
    public void Pixels_are_only_named_while_dragging_and_read_from_the_drop()
    {
        TestServices.EnsureInitialized("en");
        using var data = new DataTransfer();
        data.Add(Platform(BrowserDragFormats.MozUrl, "https://example.com/dog.jpg\nDog"));
        data.Add(DataTransferItem.Create(DataFormat.CreateBytesPlatformFormat("image/png"), Png));
        foreach (var forDrop in new[] { false, true })
        {
            var picture = BrowserDrags.Content(data, forDrop, _ => false)!.Picture!()!;
            Assert.Equal("dog.png", picture.Name);
            Assert.False(picture.IsLink);
            Assert.Equal(forDrop ? Png.Length : 0, picture.Size);
        }
    }

    private static IStorageItem StorageItem(string path) => VirtualFile.Create(Path.GetFileName(path), Png, path).Item;

    [AvaloniaFact]
    public void A_picture_dropped_on_a_donut_slice_is_saved_converted_and_only_the_converted_file_kept()
    {
        TestServices.EnsureInitialized("en");
        var store = AppHost.Get<UserDataStore>();
        var folder = UseFolder(store, saveOnlyConverted: true);
        var radial = AppHost.Get<RadialController>();
        var conversions = AppHost.Get<ConversionService>();
        try
        {
            radial.ShowForDrag(500, 500);
            var window = radial.Window!;
            var root = window.FindControl<Panel>("Root")!;
            var donut = window.DonutControl;
            var file = VirtualFile.Create("cat.png", Png);
            using var data = ChromePicture(file);

            root.RaiseEvent(new DragEventArgs(DragDrop.DragEnterEvent, data, root, new Point(5, 5), KeyModifiers.Control));
            Pump();
            var model = AppHost.Get<RadialViewModel>();
            Assert.Equal("cat.png", Path.GetFileName(Assert.Single(model.Files)));
            Assert.True(WebDrop.IsPlaceholder(model.Files[0]));
            Assert.False(file.Disposed); // the transfer isn't ended while the drag goes on

            var (at, preset) = FirstSlice(donut, model);
            var dropFile = VirtualFile.Create("cat.png", Png);
            using var dropData = ChromePicture(dropFile);
            var before = conversions.Jobs.Count;
            root.RaiseEvent(new DragEventArgs(DragDrop.DropEvent, dropData, root, donut.TranslatePoint(at, root)!.Value, KeyModifiers.Control));
            Assert.True(conversions.Jobs.Count > before, $"no conversion started for {preset}");

            var job = WaitFor(conversions.Jobs[0]);

            Assert.Equal(JobState.Completed, job.State);
            var output = Assert.Single(job.Outputs);
            Assert.Equal(folder, Path.GetDirectoryName(output));
            Assert.Equal([output], Directory.GetFiles(folder)); // the original wasn't kept
            Assert.False(File.Exists(job.Files[0].SourcePath));
            Assert.True(dropFile.Disposed);
        }
        finally
        {
            radial.Close(animate: false);
            Reset(store, folder);
        }
    }

    [AvaloniaTheory]
    [InlineData("ordinary text")]
    [InlineData("https://example.com/image.svg")]
    [InlineData("<svg><rect></svg>")]
    [InlineData("<div><svg></svg></div>")]
    [InlineData("<svg></svg><svg></svg>")]
    [InlineData("&lt;svg&gt;&lt;/svg&gt;")]
    public void Other_text_does_not_offer_files_to_the_donut(string text)
    {
        // Reading the local files asks AppHost for the platform services.
        TestServices.EnsureInitialized("en");
        using var data = new DataTransfer();
        data.Add(DataTransferItem.CreateText(text));
        Assert.False(DraggedFiles.Offered(data));
        Assert.Empty(DraggedFiles.Read(data, forDrop: true).Files);
    }

    /// <summary>A point on a slice that converts these files, and its preset.</summary>
    private static (Point At, string Preset) FirstSlice(DonutMenu donut, RadialViewModel model, string? target = null)
    {
        var center = new Point(donut.Bounds.Width / 2, donut.Bounds.Height / 2);
        var radius = model.OuterRadius * 0.75;
        for (var degrees = 0; degrees < 360; degrees += 5)
        {
            var angle = degrees * Math.PI / 180;
            var p = new Point(center.X + radius * Math.Cos(angle), center.Y + radius * Math.Sin(angle));
            var hit = donut.HitTest(p);
            if (hit.Kind == DonutHitKind.Segment && model.PresetAt(hit.Index, -1) is { } preset && donut.Converts(hit)
                && (target is null || preset.TargetFormat == target))
                return (p, preset.Id);
        }
        throw new InvalidOperationException("No slice converts a PNG.");
    }

    [AvaloniaFact]
    public void A_picture_dropped_on_the_drop_zone_opens_the_donut_for_it_and_closing_lets_it_go()
    {
        TestServices.EnsureInitialized("en");
        var vm = new MainWindowViewModel(AppHost.Services, AppHost.Get<TsuFiles.Core.Localization.ILocalizer>(), AppHost.Get<UpdateService>(), AppHost.Get<UserDataStore>());
        vm.Navigate("home");
        var window = new MainWindow { DataContext = vm, Width = 1080, Height = 820 };
        window.Show();
        Pump();
        var radial = AppHost.Get<RadialController>();
        try
        {
            var page = window.GetVisualDescendants().OfType<HomePage>().Single();
            var zone = page.FindControl<Border>("DropZone")!;
            var file = VirtualFile.Create("cat.png", Png);
            using var data = ChromePicture(file);

            zone.RaiseEvent(new DragEventArgs(DragDrop.DropEvent, data, zone, new Point(20, 20), KeyModifiers.None));
            Pump();

            var model = AppHost.Get<RadialViewModel>();
            Assert.True(radial.IsVisible);
            Assert.True(model.IsClickMode);
            Assert.Equal("cat.png", Path.GetFileName(Assert.Single(model.Files)));
            Assert.NotEmpty(model.Presets);
            Assert.False(file.Disposed);

            radial.Close(animate: false);
            Assert.True(file.Disposed);
        }
        finally
        {
            radial.Close(animate: false);
            window.Close();
        }
    }

    [AvaloniaFact]
    public void A_picture_dropped_on_the_drop_zone_joins_the_queue_when_the_setting_asks_for_it()
    {
        TestServices.EnsureInitialized("en");
        var store = AppHost.Get<UserDataStore>();
        var collect = store.Settings.CollectDroppedFiles;
        store.Settings.CollectDroppedFiles = true;
        var downloads = Directory.CreateTempSubdirectory("tsufiles-queue-downloads-").FullName;
        store.Settings.BrowserDrops.Folder = downloads;
        var vm = new MainWindowViewModel(AppHost.Services, AppHost.Get<TsuFiles.Core.Localization.ILocalizer>(), AppHost.Get<UpdateService>(), store);
        vm.Navigate("home");
        var window = new MainWindow { DataContext = vm, Width = 1080, Height = 820 };
        window.Show();
        Pump();
        var radial = AppHost.Get<RadialController>();
        try
        {
            var page = window.GetVisualDescendants().OfType<HomePage>().Single();
            var zone = page.FindControl<Border>("DropZone")!;
            var file = VirtualFile.Create("cat.png", Png);
            using var data = ChromePicture(file);
            // The donut's files as they were: a donut an earlier test left behind must not count as this drop's.
            var donutFiles = AppHost.Get<RadialViewModel>().Files.ToList();

            zone.RaiseEvent(new DragEventArgs(DragDrop.DropEvent, data, zone, new Point(20, 20), KeyModifiers.None));
            var model = Assert.IsType<TsuFiles.App.ViewModels.Pages.HomePageViewModel>(vm.CurrentPage);
            // The file is saved first, on a background thread; the queue takes it once it is on disk.
            for (var i = 0; i < 500 && model.Queue.Count == 0; i++)
            {
                Pump();
                Thread.Sleep(10);
            }

            var queued = Assert.Single(model.QueuedPaths);
            Assert.Equal("cat.png", Path.GetFileName(queued));
            Assert.True(File.Exists(queued));
            // Saved into the download folder, as the crop overlay does: the result goes next to it there, not into a
            // work folder that the next start deletes.
            Assert.Equal(downloads, Path.GetDirectoryName(queued));
            // The donut was not offered the file.
            Assert.Equal(donutFiles, AppHost.Get<RadialViewModel>().Files);
            Assert.True(file.Disposed);
        }
        finally
        {
            radial.Close(animate: false);
            window.Close();
            // The queue is shared by the whole app: the test's file must not stay in it for the next test.
            AppHost.Get<StagedFiles>().Clear();
            store.Settings.CollectDroppedFiles = collect;
            store.Settings.BrowserDrops.Folder = "";
            Directory.Delete(downloads, true);
        }
    }
}
