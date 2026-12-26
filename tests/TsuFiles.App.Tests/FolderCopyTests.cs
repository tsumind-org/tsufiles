using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using TsuFiles.App.Controls;
using TsuFiles.App.Services;
using TsuFiles.App.ViewModels;
using TsuFiles.App.ViewModels.Pages;
using TsuFiles.App.Views;
using TsuFiles.Core.Formats;
using TsuFiles.Core.Localization;
using TsuFiles.Core.Presets;
using TsuFiles.Core.Settings;
using TsuFiles.Core.Web;

namespace TsuFiles.App.Tests;

[Collection("Motion")]
public class FolderCopyTests
{
    private static Preset Copy(string name, string folder) => new()
    {
        Name = name,
        Kind = PresetKind.CopyToFolder,
        TargetFormat = Preset.CopyTarget,
        Output = new OutputRule { Location = OutputLocation.CustomFolder, CustomFolder = folder }
    };

    [AvaloniaFact]
    public async Task Cancelling_ask_creates_no_job_and_releases_the_browser_drop()
    {
        TestServices.EnsureInitialized("en");
        var service = AppHost.Get<ConversionService>();
        var count = service.Jobs.Count;
        var owner = new Owner();
        using var drop = new WebDrop([WebDropItem.FromStream("a.png", _ => throw new Exception("Must not download"), owner: owner)], WebDrop.DefaultWorkRoot);
        var preset = Copy("Ask", ""); preset.Output.AskEveryTime = true;
        var result = await service.AskThenStartAsync(drop.Placeholders, preset, drop, (_, one) =>
        {
            Assert.True(one);
            return Task.FromResult<Preset?>(null);
        });
        Assert.Null(result); Assert.Equal(count, service.Jobs.Count);
        Assert.True(owner.Disposed); Assert.False(Directory.Exists(drop.WorkFolder));
    }

    private sealed class Owner : IDisposable
    {
        public bool Disposed { get; private set; }
        public void Dispose() => Disposed = true;
    }

    [AvaloniaFact]
    public void Copy_is_usable_for_unknown_types_folders_and_every_profile()
    {
        TestServices.EnsureInitialized("en");
        var availability = AppHost.Get<PresetAvailability>();
        var copy = Copy("Projects", "C:\\Projects");
        Assert.Null(availability.Check(copy, []));
        foreach (var format in FormatRegistry.Known)
            Assert.Null(availability.Check(copy, [format]));
        Assert.True(copy.IsTool);
        Assert.False(copy.IsCropTool);
        Assert.DoesNotContain(BuiltInData.CreatePresets(), p => p.IsCopyToFolder);
    }
}
