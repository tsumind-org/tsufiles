// State of the live donut toolbar: which files are being converted and which presets are offered.

using CommunityToolkit.Mvvm.ComponentModel;
using TsuFiles.App.Controls;
using TsuFiles.App.Services;
using TsuFiles.Core.Formats;
using TsuFiles.Core.Localization;
using TsuFiles.Core.Presets;
using TsuFiles.Core.Profiles;
using TsuFiles.Core.Settings;

namespace TsuFiles.App.ViewModels;

public sealed partial class RadialViewModel(UserDataStore store, ILocalizer loc, PresetAvailability availability) : ObservableObject
{
    [ObservableProperty] private IReadOnlyList<DonutItem> _items = [];
    [ObservableProperty] private string _centerTitle = "";
    [ObservableProperty] private string? _centerSubtitle;

    /// <summary>The job the progress ring shows, for the download badge above it; null when the ring shows none.</summary>
    [ObservableProperty] private JobViewModel? _progressJob;
    [ObservableProperty] private double _outerRadius = 150;
    [ObservableProperty] private double _holeRatio = 0.42;
    [ObservableProperty] private double _sliceOpacity = 0.96;

    /// <summary>The output format under the slices' names.</summary>
    [ObservableProperty] private bool _showCaptions = true;

    /// <summary>
    /// 0 while a drag gesture waits for files, 1 otherwise. The gesture starts before anyone knows what is being
    /// dragged (a file, text, or nothing: Ctrl + a rubber-band selection), so the donut only appears when files enter.
    /// </summary>
    [ObservableProperty] private double _donutOpacity = 1;

    /// <summary>
    /// Background of the window while the donut is hidden: practically invisible, but not fully transparent, so
    /// Windows still delivers the drag to this window and the files can arrive.
    /// </summary>
    [ObservableProperty] private string _hitBackground = "Transparent";

    /// <summary>Files the donut will convert (empty while waiting for a drag to enter).</summary>
    public IReadOnlyList<string> Files { get; private set; } = [];

    /// <summary>Presets in slice order.</summary>
    public IReadOnlyList<Preset> Presets { get; private set; } = [];

    /// <summary>The preset that slice <paramref name="index"/> converts with; null when there is none or it can't convert these files.</summary>
    public Preset? PresetAt(int index) =>
        index >= 0 && index < Items.Count && Items[index].IsEnabled ? Presets[index] : null;

    /// <summary>True when opened with known files (keyboard, context menu, drop zone): slices are clicked.</summary>
    public bool IsClickMode { get; private set; }

    public bool HasFiles => Files.Count > 0;

    /// <summary>Drag mode before any file entered: an empty ring saying "Bring files here".</summary>
    public void ResetForDrag()
    {
        IsClickMode = false;
        Files = [];
        ApplyAppearance();
        (Presets, Items) = ([], []);
        CenterTitle = loc["donut.center_drag"];
        CenterSubtitle = null;
        DonutOpacity = 0;
        HitBackground = "#01000000";
    }

    /// <summary>Fills the donut for the given files.</summary>
    public void Load(IReadOnlyList<string> files, bool clickMode)
    {
        IsClickMode = clickMode;
        Files = files;
        DonutOpacity = 1;
        HitBackground = "Transparent";
        ApplyAppearance();

        // A Shapefile selected with its .dbf, .shx, ... picks the donut of the .shp, not the one for unknown files, and
        // counts as one file.
        var folders = files.Where(Directory.Exists).ToHashSet(TsuFiles.Core.Platform.FileSystemPaths.Comparer);
        var mainFiles = CompanionFiles.WithoutCompanions(files.Where(p => !folders.Contains(p)).ToList()).ToHashSet(TsuFiles.Core.Platform.FileSystemPaths.Comparer);
        var counted = files.Where(p => folders.Contains(p) || mainFiles.Contains(p)).ToList();
        var foldersOnly = counted.Count > 0 && counted.All(folders.Contains);
        var profile = (foldersOnly ? store.Profiles.FirstOrDefault(p => p.Id == "folders") : null)
            ?? ProfileSelector.Select(store.Profiles, counted);
        var formats = ProfileSelector.DetectFormats(counted.Where(p => !folders.Contains(p))).ToList();
        if (folders.Count > 0)
            formats.Add(FormatRegistry.FindById(FormatRegistry.Folder)!);
        // A turned-off field still shows the formats of the dropped files' own fields (FORMAT-RULES rule 4): a font file
        // offers font conversions with Fonts off.
        var off = store.Settings.TurnedOffFields
            .Except(formats.SelectMany(FormatFields.Of).Select(field => field.Id), StringComparer.OrdinalIgnoreCase)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        // A slice that can't convert these files is greyed out and says why.
        Presets = (profile?.PresetIds ?? []).Select(store.FindPreset).OfType<Preset>()
            .Where(p => FormatFields.IsShown(p.TargetFormat, off)).ToList();
        Items = Presets.Select(p => ItemOf(p, formats)).ToList();

        CenterTitle = formats.Count == 1
            ? loc.Format("donut.files_same", counted.Count, formats[0].DisplayName)
            : loc.Format("donut.files_mixed", counted.Count);
        CenterSubtitle = clickMode ? loc["donut.close_hint"] : null;
    }

    private DonutItem ItemOf(Preset p, IReadOnlyList<FileFormat> formats)
    {
        var reason = availability.Check(p, formats);
        return new DonutItem
        {
            Id = p.Id,
            Label = loc.DonutName(p),
            Caption = p.IsCopyToFolder ? loc[p.Output.MoveInsteadOfCopy ? "presets.move_to_folder" : "presets.copy_to_folder"]
                : p.TargetFormat == BuiltInData.SameAsSource
                    ? string.Join("/", formats.Select(f => f.DisplayName).Take(2))
                    : FormatLabels.NameOf(loc, p.TargetFormat),
            KeepsCaption = p.IsCopyToFolder,
            IsEnabled = reason is null,
            DisabledReason = reason,
        };
    }

    /// <summary>Updates the centre hint for the emphasised slice.</summary>
    public void ShowHint(int index, bool centerHot)
    {
        if (centerHot)
            CenterSubtitle = loc["donut.cancel"];
        else if (index >= 0 && index < Items.Count)
            CenterSubtitle = Items[index].IsEnabled
                ? loc.Format(IsClickMode ? "donut.click_to" : "donut.drop_to", Items[index].Label)
                : Items[index].DisabledReason;
        else
            CenterSubtitle = IsClickMode ? loc["donut.close_hint"] : null;
    }

    private void ApplyAppearance()
    {
        OuterRadius = Math.Clamp(store.Settings.Donut.OuterRadius, 100, 240);
        HoleRatio = store.Settings.Donut.HoleRatio;
        SliceOpacity = Math.Clamp(store.Settings.Donut.Opacity, DonutSettings.MinOpacity, 1);
        ShowCaptions = store.Settings.Donut.ShowCaptions;
    }
}
