// The clipboard switch of a keyboard shortcut: off by default, turned on by the user for keys of their own choosing
// in Settings > Shortcuts. Its results go back on the clipboard, and the log says how many files failed.

using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using Microsoft.Extensions.Logging;
using TsuFiles.App.Services;
using TsuFiles.App.Services.Triggers;
using TsuFiles.App.ViewModels.Pages;
using TsuFiles.Core.Conversion;
using TsuFiles.Core.Localization;
using TsuFiles.Core.Platform;
using TsuFiles.Core.Presets;
using TsuFiles.Core.Settings;
using TsuFiles.Core.Web;

namespace TsuFiles.App.Tests;

public class ClipboardShortcutTests
{
    /// <summary>A shortcut as a user sets it up: their own keys, the clipboard switch on.</summary>
    private static TriggerGesture Chosen() => new()
    {
        Kind = TriggerKind.KeyChord,
        Modifiers = ModifierKeys.Ctrl | ModifierKeys.Alt,
        Key = "V",
        Button = TriggerMouseButton.None,
        Scope = TriggerScope.Anywhere,
        Clipboard = true,
    };

    [Fact]
    public void The_keys_the_user_chose_fire_their_clipboard_shortcut()
    {
        var detector = new GestureDetector();
        detector.Configure([Chosen()]);
        TriggerGesture? fired = null;
        detector.KeyChordTriggered += (g, _, _) => fired = g;

        detector.KeyDown("V", ModifierKeys.Ctrl);
        Assert.Null(fired);
        detector.KeyDown("V", ModifierKeys.Ctrl | ModifierKeys.Alt);

        Assert.NotNull(fired);
        Assert.True(fired.Clipboard);
    }

    [Fact]
    public async Task A_partly_failed_clipboard_job_copies_its_outputs_and_logs_the_failed_count()
    {
        var dir = Directory.CreateTempSubdirectory("filee-clipboard-").FullName;
        var output = Path.Combine(dir, "shot.jpg");
        File.WriteAllBytes(output, [1]);
        await using var queue = new JobQueue(new ConverterCatalog([]));
        var platform = new ClipboardPlatform();
        var log = new CapturingLogger();
        var service = new ConversionService(queue, new UserDataStore(dir), new KeyLocalizer(), platform, new WebDownloader(), log);
        try
        {
            // One of three converted: its output replaces the copied files, and the log carries the two failures.
            var partly = new ConversionJob([Path.Combine(dir, "a.png"), Path.Combine(dir, "b.png"), Path.Combine(dir, "c.png")],
                new Preset { TargetFormat = "jpg" }, "JPG");
            partly.Files[0].State = FileState.Done;
            partly.Files[0].Outputs.Add(output);
            partly.Files[1].State = FileState.Failed;
            partly.Files[2].State = FileState.Failed;

            service.CopyResults(partly);

            Assert.Equal([output], Assert.Single(platform.Calls));
            Assert.Contains(log.Messages, m => m.Contains("Put 1 converted file(s) on the clipboard; 2 file(s) failed"));

            // Nothing converted: the clipboard is left alone, and the log still says how many failed.
            var none = new ConversionJob([Path.Combine(dir, "x.png")], new Preset { TargetFormat = "jpg" }, "JPG");
            none.Files[0].State = FileState.Failed;

            service.CopyResults(none);

            Assert.Single(platform.Calls); // no second copy
            Assert.Contains(log.Messages, m => m.Contains("made nothing to put on the clipboard; 1 file(s) failed"));
        }
        finally
        {
            try { Directory.Delete(dir, true); } catch (IOException) { }
        }
    }

    private sealed class CapturingLogger : ILogger<ConversionService>
    {
        public List<string> Messages { get; } = [];

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter) => Messages.Add(formatter(state, exception));

        public bool IsEnabled(LogLevel logLevel) => true;

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
    }

    private sealed class ClipboardPlatform : IPlatformServices
    {
        public List<IReadOnlyList<string>> Calls { get; } = [];

        public bool SupportsClipboard => true;

        public bool CopyToClipboard(IReadOnlyList<string> paths)
        {
            Calls.Add(paths);
            return true;
        }

        public ForegroundWindowInfo? GetForegroundWindow() => null;
        public bool IsFileManagerAt(int x, int y) => false;
        public string? ProcessNameAt(int x, int y) => null;
        public IReadOnlyList<string> GetFileManagerSelection() => [];
        public int SystemDragThreshold => 4;
        public bool PrefersReducedMotion => false;
        public void SetStartWithSystem(bool enabled, string executablePath) { }
        public void SetContextMenu(bool enabled, string executablePath, string label) { }
        public ModernContextMenuState GetModernContextMenuState(string executablePath) => ModernContextMenuState.Unsupported;
        public Task<ModernContextMenuResult> SetModernContextMenuAsync(bool enabled, string executablePath) =>
            Task.FromResult(new ModernContextMenuResult(false));
        public void RevealInFileManager(string path) { }
        public void OpenFile(string path) { }
        public void RaiseTopmost(nint windowHandle) { }
    }
}
