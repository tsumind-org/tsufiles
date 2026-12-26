// Decides whether a preset can run for a set of files and why not — used to grey out donut slices.

using TsuFiles.Core.Conversion;
using TsuFiles.Core.Formats;
using TsuFiles.Core.Localization;
using TsuFiles.Core.Presets;

namespace TsuFiles.App.Services;

public enum PresetUse { Usable, NeedsPackage, Unusable }

/// <summary>Why a preset can or cannot run; usable presets have no reason.</summary>
public readonly record struct PresetJudgement(PresetUse Use, string? Reason);

public sealed class PresetAvailability
{
    private readonly ConverterCatalog _catalog;
    private readonly ILocalizer _loc;
    private readonly IReadOnlyList<EnginePackageState> _packages;
    private readonly Func<RoutePlanner> _installedPlanner;

    public PresetAvailability(ConverterCatalog catalog, ILocalizer loc, EngineDownloadService downloads)
        : this(catalog, loc, downloads.Packages) { }

    internal PresetAvailability(ConverterCatalog catalog, ILocalizer loc, IReadOnlyList<EnginePackageState> packages)
        : this(catalog, loc, packages, catalog.CreatePlanner) { }

    internal PresetAvailability(ConverterCatalog catalog, ILocalizer loc, IReadOnlyList<EnginePackageState> packages,
        Func<RoutePlanner> installedPlanner)
    {
        _catalog = catalog;
        _loc = loc;
        _packages = packages;
        _installedPlanner = installedPlanner;
    }

    /// <summary>
    /// Returns <c>null</c> when at least one of <paramref name="formats"/> can be converted with the preset,
    /// otherwise a localized reason — naming the optional engine to download when that would help.
    /// </summary>
    public string? Check(Preset preset, IReadOnlyList<FileFormat> formats) =>
        Evaluate(preset, formats, _installedPlanner,
            possible => PackageEnabling(possible, p => _catalog.CreatePlanner(p.Package.ConverterIds))).Reason;

    private EnginePackageState? PackageEnabling(Func<RoutePlanner, bool> possible, Func<EnginePackageState, RoutePlanner> plannerFor) =>
        _packages.FirstOrDefault(p => !p.IsInstalled && possible(plannerFor(p)));

    private PresetJudgement Evaluate(Preset preset, IReadOnlyList<FileFormat> formats,
        Func<RoutePlanner> installedPlanner, Func<Func<RoutePlanner, bool>, EnginePackageState?> packageEnabling)
    {
        if (preset.IsCopyToFolder)
            return new(PresetUse.Usable, null);
        // Single-file compressors also implement combining, but cannot hold a directory tree.
        if (formats.Count > 0 && formats.All(f => f.Id == FormatRegistry.Folder) && !BuiltInData.AcceptsFolders(preset))
            return new(PresetUse.Unusable, _loc["error.no_route"]);

        // "Compress into one archive" packs the files as they are, so any file works, even of an unknown type.
        if (preset.PacksIntoOneArchive)
        {
            var archive = FormatRegistry.Get(preset.TargetFormat).Id;
            return _catalog.All.OfType<IFileCombiner>().Any(c => c.CanCombineInto(archive))
                ? new(PresetUse.Usable, null) : new(PresetUse.Unusable, _loc["error.no_route"]);
        }

        if (formats.Count == 0)
            return new(PresetUse.Unusable, _loc["error.unsupported_source"]);

        var merge = preset.Pdf.MergeIntoSingle && preset.TargetFormat == "pdf";
        var turns = preset.Image.TurnsOrMirrors;
        string TargetFor(FileFormat f) => preset.TargetFormat != BuiltInData.SameAsSource ? preset.TargetFormat
            : preset.CropsVideo ? VideoCrop.TargetFor(f.Id) : f.Id;
        var copiesUnturned = false;
        bool Possible(RoutePlanner planner) => formats.Any(f =>
        {
            var target = TargetFor(f);
            if (merge && f.Id == "pdf" && !turns && !preset.RecognizesTextOf(f.Id))
                return true; // merged as it is
            var frames = preset.SavesFramesOf(f.Id);
            var motion = preset.ExtractsMotionOf(f.Id);
            var ocr = preset.RecognizesTextOf(f.Id);
            if (!turns)
                return planner.CanConvert(f.Id, target, frames, motionPhoto: motion, ocr: ocr);
            // Rotate / flip: a route only counts when an engine on it turns images (not a PDF or a video copied).
            if (planner.Plan(f.Id, target, frames, motionPhoto: motion, ocr: ocr) is not { } route)
                return false;
            if (route.FirstTransformStep() >= 0)
                return true;
            copiesUnturned = true;
            return false;
        });

        if (Possible(installedPlanner()))
            return new(PresetUse.Usable, null);
        // It converts these files, just without turning them: say that, not "no engine" or "download one".
        if (copiesUnturned)
            return new(PresetUse.Unusable, _loc["error.cannot_turn"]);
        return packageEnabling(Possible) is { } package
            ? new(PresetUse.NeedsPackage, _loc.Format("engine.reason.needs_package", package.Name))
            : new(PresetUse.Unusable, _loc["error.no_route"]);
    }
}
