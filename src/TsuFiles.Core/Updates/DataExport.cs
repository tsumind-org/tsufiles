// TsuFiles (Phase REL1 R2, APP_INTEGRITY.md I6, LOCAL_SYNC.md 9): "Xuất dữ liệu" của modal khoá - không bao giờ giam dữ liệu
// của người dùng để ép cập nhật.

using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;

namespace TsuFiles.Core.Updates;

public sealed record ExportedFile(string Name, long Size, string Sha256);

/// <summary>
/// Gói các tệp dữ liệu của người dùng (cài đặt, mẫu, hồ sơ thanh công cụ, lịch sử) vào một tệp zip kèm <c>manifest.json</c>
/// (tên, cỡ, SHA-256 từng tệp). Tệp người dùng chuyển đổi không nằm trong thư mục dữ liệu - chúng vẫn ở chỗ người dùng để.
/// An toàn: chỉ đúng các tên tệp cố định (không duyệt thư mục, không theo liên kết), không ghi đè tệp có sẵn, lỗi giữa
/// chừng xoá tệp zip dở.
/// </summary>
public static class DataExport
{
    public const string ManifestEntry = "manifest.json";
    public const string Format = "tsufiles-export/1";

    /// <summary>Tệp dữ liệu của UserDataStore (cùng tên với Settings/UserDataStore.cs).</summary>
    public static readonly IReadOnlyList<string> DataFiles = ["settings.json", "presets.json", "profiles.json", "history.json"];

    /// <summary>Tên gợi ý cho hộp thoại lưu.</summary>
    public static string SuggestedName(DateTimeOffset now) =>
        "tsufiles-du-lieu-" + now.ToLocalTime().ToString("yyyyMMdd-HHmm", System.Globalization.CultureInfo.InvariantCulture) + ".zip";

    /// <summary>Ghi <paramref name="archivePath"/> (phải chưa có); trả các tệp đã gói.</summary>
    public static IReadOnlyList<ExportedFile> Export(string dataDirectory, string archivePath)
    {
        ArgumentNullException.ThrowIfNull(dataDirectory);
        ArgumentNullException.ThrowIfNull(archivePath);
        var files = new List<ExportedFile>();
        // CreateNew ném lỗi khi tệp đã có: tệp đó là của người dùng, không bao giờ xoá.
        var stream = new FileStream(archivePath, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        try
        {
            using (stream)
            using (var zip = new ZipArchive(stream, ZipArchiveMode.Create))
            {
                foreach (var name in DataFiles)
                {
                    var path = Path.Combine(dataDirectory, name);
                    var info = new FileInfo(path);
                    if (!info.Exists || info.LinkTarget is not null)
                        continue;
                    var bytes = File.ReadAllBytes(path);
                    var entry = zip.CreateEntry(name, CompressionLevel.Optimal);
                    using (var output = entry.Open())
                        output.Write(bytes);
                    files.Add(new ExportedFile(name, bytes.LongLength, Convert.ToHexStringLower(SHA256.HashData(bytes))));
                }
                var manifest = zip.CreateEntry(ManifestEntry, CompressionLevel.Optimal);
                using var writer = new Utf8JsonWriter(manifest.Open(), new JsonWriterOptions { Indented = true });
                writer.WriteStartObject();
                writer.WriteString("format", Format);
                writer.WriteString("product", ManifestKeys.Product);
                writer.WriteStartArray("files");
                foreach (var file in files)
                {
                    writer.WriteStartObject();
                    writer.WriteString("name", file.Name);
                    writer.WriteNumber("size", file.Size);
                    writer.WriteString("sha256", file.Sha256);
                    writer.WriteEndObject();
                }
                writer.WriteEndArray();
                writer.WriteEndObject();
            }
            return files;
        }
        catch
        {
            try
            {
                File.Delete(archivePath);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
            }
            throw;
        }
    }
}
