// Options earlier versions had (ADR-0014 took them out). The history keeps the preset of a failed job to run it again:
// one that asked for a watermark or a password must not come back as a PDF without it.

using System.Text.Json;

namespace TsuFiles.Core.Presets;

/// <summary>Sorts the keys of a saved preset that TsuFiles doesn't know: only those that changed the result are kept.</summary>
internal static class RemovedOptions
{
    /// <summary>The PDF options that asked for something; null when there are none.</summary>
    public static Dictionary<string, JsonElement>? OfPdf(Dictionary<string, JsonElement>? unknown)
    {
        var kept = new Dictionary<string, JsonElement>(StringComparer.OrdinalIgnoreCase);
        foreach (var (key, value) in unknown ?? [])
        {
            switch (key.ToLowerInvariant())
            {
                // The password itself is never kept or written again, only that there was one.
                case "password" or "protectedpassword" when HasText(value):
                case "passwordleftout" when value.ValueKind == JsonValueKind.True:
                    kept["passwordLeftOut"] = JsonElement.Parse("true");
                    break;
                case "watermark" or "pagerange" when HasText(value):
                case "pagenumbers" or "splitpages" or "removemetadata" when value.ValueKind == JsonValueKind.True:
                case "compression" or "rotation" when Chosen(value, "None"):
                case "pagesize" when Chosen(value, "FitImage"):
                case "pagespersheet" when value.ValueKind == JsonValueKind.Number && value.GetDouble() > 1:
                    kept[key] = value;
                    break;
            }
        }
        return kept.Count > 0 ? kept : null;
    }

    /// <summary>The same for the pictures: only what showed in a PDF (or left out who took a photo, and where).</summary>
    public static Dictionary<string, JsonElement>? OfImage(Dictionary<string, JsonElement>? unknown)
    {
        var kept = new Dictionary<string, JsonElement>(StringComparer.OrdinalIgnoreCase);
        foreach (var (key, value) in unknown ?? [])
        {
            switch (key.ToLowerInvariant())
            {
                case "keepmetadata" when value.ValueKind == JsonValueKind.False:
                case "grayscale" or "removebackground" when value.ValueKind == JsonValueKind.True:
                // Saved next to a resize of "None", so that one says nothing about these two.
                case "customsize" when value.ValueKind == JsonValueKind.Object:
                case "minshortedge" when value.ValueKind == JsonValueKind.Number && value.GetDouble() > 0:
                case "resize" or "rotation" or "flip" when Chosen(value, "None"):
                    kept[key] = value;
                    break;
            }
        }
        return kept.Count > 0 ? kept : null;
    }

    /// <summary>The same for the preset itself: PDF/A was an option of its documents.</summary>
    public static Dictionary<string, JsonElement>? OfPreset(Dictionary<string, JsonElement>? unknown)
    {
        foreach (var (key, value) in unknown ?? [])
        {
            if (key.Equals("document", StringComparison.OrdinalIgnoreCase) && value.ValueKind == JsonValueKind.Object
                && value.EnumerateObject().Any(o => o.Name.Equals("pdfA", StringComparison.OrdinalIgnoreCase) && o.Value.ValueKind == JsonValueKind.True))
                return new() { ["document"] = value };
        }
        return null;
    }

    private static bool HasText(JsonElement value) =>
        value.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(value.GetString());

    /// <summary>An enum saved by name (or, in old files, by number) that isn't its first value.</summary>
    private static bool Chosen(JsonElement value, string first) => value.ValueKind switch
    {
        JsonValueKind.String => !string.Equals(value.GetString(), first, StringComparison.OrdinalIgnoreCase),
        JsonValueKind.Number => value.GetDouble() != 0,
        _ => false,
    };
}
