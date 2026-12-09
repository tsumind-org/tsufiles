// TsuFiles: văn bản của dòng lệnh, đọc từ file dịch của ứng dụng (nhúng sẵn): thông báo lỗi của từng file và tên
// các preset có sẵn. Luôn tiếng Việt (vi.json, ADR-0021 - không dò ngôn ngữ hệ thống, không biến môi trường chọn ngôn
// ngữ); thiếu chuỗi nào thì lấy bản tiếng Anh kế thừa từ upstream (en.json).

using System.Globalization;
using System.Text.Json;
using TsuFiles.Core;
using TsuFiles.Core.Localization;

namespace TsuFiles.Cli;

/// <summary>Ngôn ngữ của dòng lệnh: luôn "vi" (ADR-0021, phiếu HD-0018).</summary>
internal static class CliLanguage
{
    /// <summary>
    /// Ngôn ngữ đang dùng: <see cref="ForkDefaults.DefaultLanguage"/>. Chỉ test kế thừa từ upstream (kiểm câu tiếng Anh)
    /// đặt "en"; sản phẩm không có đường nào chọn tiếng Anh.
    /// </summary>
    public static string Current { get; set; } = ForkDefaults.DefaultLanguage;

    public static bool IsVietnamese => Current == "vi";

    /// <summary>Chọn câu theo ngôn ngữ đang dùng.</summary>
    public static string T(string vietnamese, string english) => ForkDefaults.Brand(IsVietnamese ? vietnamese : english);
}

internal sealed class CliTexts : ILocalizer
{
    private readonly Dictionary<string, string> _texts;
    private readonly Dictionary<string, string> _fallback;

    public CliTexts() : this(CliLanguage.Current) { }

    public CliTexts(string language)
    {
        Language = language == "vi" ? "vi" : "en";
        _fallback = Load("en");
        _texts = Language == "en" ? _fallback : Load(Language);
    }

    private static Dictionary<string, string> Load(string code)
    {
        using var stream = typeof(CliTexts).Assembly.GetManifestResourceStream($"TsuFiles.Cli.{code}.json")
                           ?? throw new InvalidOperationException($"Embedded {code}.json is missing.");
        using var json = JsonDocument.Parse(stream);
        return json.RootElement.EnumerateObject()
            .Where(p => p.Value.ValueKind == JsonValueKind.String)
            .ToDictionary(p => p.Name, p => ForkDefaults.Brand(p.Value.GetString()!));
    }

    public string Language { get; }

    public string this[string key] =>
        _texts.TryGetValue(key, out var text) || _fallback.TryGetValue(key, out text) ? text : key;

    public string Format(string key, params object[] args) => string.Format(CultureInfo.InvariantCulture, this[key], args);

    public event EventHandler? LanguageChanged { add { } remove { } }
}
