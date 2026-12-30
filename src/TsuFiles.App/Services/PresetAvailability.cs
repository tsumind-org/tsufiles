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
        if (formats.Count == 0)
            return new(PresetUse.Unusable, _loc["error.unsupported_source"]);

        var merge = preset.Pdf.MergeIntoSingle && preset.TargetFormat == "pdf";
        string TargetFor(FileFormat f) => preset.TargetFormat != BuiltInData.SameAsSource ? preset.TargetFormat : f.Id;
        bool Possible(RoutePlanner planner) => formats.Any(f =>
            merge && f.Id == "pdf" && !preset.RecognizesTextOf(f.Id) // merged as it is
            || planner.CanConvert(f.Id, TargetFor(f), ocr: preset.RecognizesTextOf(f.Id)));

        if (Possible(installedPlanner()))
            return new(PresetUse.Usable, null);
        return packageEnabling(Possible) is { } package
            ? new(PresetUse.NeedsPackage, _loc.Format("engine.reason.needs_package", package.Name))
            : new(PresetUse.Unusable, _loc["error.no_route"]);
    }
}
