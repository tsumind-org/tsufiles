// Phase REL1 R2 - "Xuất dữ liệu" của modal khoá (APP_INTEGRITY.md I6).

using System.IO.Compression;
using System.Text.Json;
using TsuFiles.Core.Updates;

namespace TsuFiles.Core.Tests;

public sealed class DataExportTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("tsufiles-export-").FullName;

    public void Dispose() => Directory.Delete(_dir, true);

    [Fact]
    public void The_data_files_go_into_a_zip_with_a_manifest_of_their_hashes()
    {
        var data = Directory.CreateDirectory(Path.Combine(_dir, "data")).FullName;
        File.WriteAllText(Path.Combine(data, "settings.json"), "{\"a\":1}");
        File.WriteAllText(Path.Combine(data, "history.json"), "[]");
        File.WriteAllText(Path.Combine(data, "khac.json"), "không xuất");
        var archive = Path.Combine(_dir, "ra.zip");

        var files = DataExport.Export(data, archive);

        Assert.Equal(["settings.json", "history.json"], files.Select(f => f.Name));
        using var zip = ZipFile.OpenRead(archive);
        Assert.Equal(["settings.json", "history.json", DataExport.ManifestEntry], zip.Entries.Select(e => e.FullName));
        using var manifest = JsonDocument.Parse(zip.GetEntry(DataExport.ManifestEntry)!.Open());
        Assert.Equal(DataExport.Format, manifest.RootElement.GetProperty("format").GetString());
        Assert.Equal(64, manifest.RootElement.GetProperty("files")[0].GetProperty("sha256").GetString()!.Length);
    }

    [Fact]
    public void An_existing_file_is_never_overwritten_nor_deleted()
    {
        var archive = Path.Combine(_dir, "co-san.zip");
        File.WriteAllText(archive, "của người dùng");
        Assert.Throws<IOException>(() => DataExport.Export(_dir, archive));
        Assert.Equal("của người dùng", File.ReadAllText(archive));
    }

    [Fact]
    public void The_suggested_name_carries_the_date()
    {
        Assert.Matches(@"^tsufiles-du-lieu-\d{8}-\d{4}\.zip$", DataExport.SuggestedName(DateTimeOffset.Now));
    }
}
