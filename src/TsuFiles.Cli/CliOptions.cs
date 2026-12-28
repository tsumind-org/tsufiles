// Parses the "tsufiles" command line. Kept dependency-free: a handful of commands and options.

using TsuFiles.Core.Platform;
using TsuFiles.Core.Presets;

namespace TsuFiles.Cli;

/// <summary>A parsed command line. <see cref="Error"/> is set when the arguments are wrong.</summary>
internal sealed record CliOptions
{
    public string Command { get; init; } = "help";
    public List<string> Inputs { get; } = [];
    public string? To { get; set; }
    public string? Preset { get; set; }
    public string? Output { get; set; }
    public bool Recursive { get; set; }
    public FileSortOrder? Sort { get; set; }
    public int? Quality { get; set; }
    public string? Pages { get; set; }
    public PdfWordLayout? WordLayout { get; set; }

    /// <summary>--ocr: recognize the text of scans in these Tesseract languages ("vie", "vie+eng").</summary>
    public string? Ocr { get; set; }
    public ConflictPolicy? Conflict { get; set; }
    public bool Json { get; set; }
    public bool Quiet { get; set; }
    public bool MoveOriginals { get; set; }
    public bool KeepDates { get; set; }

    public double? SettleSeconds { get; set; }
    public string? Error { get; set; }

    public static readonly string[] Commands = ["convert", "watch", "formats", "presets", "engines", "update", "help", "version"];

    public static CliOptions Parse(IReadOnlyList<string> args)
    {
        if (args.Count == 0)
            return new CliOptions { Command = "help" };
        var first = args[0].ToLowerInvariant();
        var command = first switch
        {
            "-h" or "--help" or "/?" => "help",
            "-v" or "--version" => "version",
            _ => first,
        };
        var options = new CliOptions { Command = command };
        if (!Commands.Contains(command))
        {
            options.Error = command == "share"
                ? CliLanguage.T("Lệnh 'share' đã bỏ: TsuFiles không còn gửi, nhận tệp qua mạng nội bộ.",
                    "The 'share' command is gone: TsuFiles no longer sends or receives files over the local network.")
                : CliLanguage.T($"Lệnh không xác định '{args[0]}'.", $"Unknown command '{args[0]}'.");
            return options;
        }

        for (var i = 1; i < args.Count; i++)
        {
            var arg = args[i];
            string? Value()
            {
                if (i + 1 < args.Count)
                    return args[++i];
                options.Error ??= $"{arg} needs a value.";
                return null;
            }

            switch (arg.ToLowerInvariant())
            {
                case "-t" or "--to":
                    options.To = Value();
                    break;
                case "-p" or "--preset":
                    options.Preset = Value();
                    break;
                case "-o" or "--output":
                    options.Output = Value();
                    break;
                case "-r" or "--recursive":
                    options.Recursive = true;
                    break;
                case "--sort":
                    var sort = Value();
                    if (sort is not null)
                    {
                        options.Sort = sort.ToLowerInvariant() switch
                        {
                            "name" => FileSortOrder.NameAscending,
                            "name-desc" => FileSortOrder.NameDescending,
                            "modified" => FileSortOrder.ModifiedAscending,
                            "modified-desc" => FileSortOrder.ModifiedDescending,
                            "created" => FileSortOrder.CreatedAscending,
                            "created-desc" => FileSortOrder.CreatedDescending,
                            _ => null,
                        };
                        if (options.Sort is null)
                            options.Error ??= CliLanguage.T("--sort phải là name, name-desc, modified, modified-desc, created hoặc created-desc.", "--sort must be name, name-desc, modified, modified-desc, created or created-desc.");
                    }
                    break;
                case "-q" or "--quality":
                    var quality = Value();
                    if (quality is not null)
                    {
                        if (int.TryParse(quality, out var q) && q is >= 1 and <= 100)
                            options.Quality = q;
                        else
                            options.Error ??= CliLanguage.T("--quality phải là số từ 1 đến 100.", "--quality must be a number from 1 to 100.");
                    }
                    break;
                case "--pages":
                    var pages = Value();
                    if (pages is not null)
                    {
                        var check = TsuFiles.Core.Conversion.PageRange.Check(pages, null);
                        if (check.IsValid)
                            options.Pages = check.Text;
                        else
                            options.Error ??= CliLanguage.T("--pages phải là số trang hoặc khoảng trang tính từ 1, ví dụ 13-55 hoặc 1-3,8,12-15.", "--pages must be page numbers or ranges from 1, e.g. 13-55 or 1-3,8,12-15.");
                    }
                    break;
                case "--word-layout":
                    var layout = Value();
                    if (layout is not null)
                    {
                        options.WordLayout = layout.ToLowerInvariant() switch
                        {
                            "exact" => PdfWordLayout.Exact,
                            "flowing" => PdfWordLayout.Flowing,
                            _ => null,
                        };
                        if (options.WordLayout is null)
                            options.Error ??= CliLanguage.T("--word-layout phải là exact hoặc flowing.", "--word-layout must be exact or flowing.");
                    }
                    break;
                case "--ocr":
                    var ocr = Value();
                    if (ocr is not null)
                    {
                        if (System.Text.RegularExpressions.Regex.IsMatch(ocr, @"^[a-z_]{3,10}(\+[a-z_]{3,10})*$"))
                            options.Ocr = ocr;
                        else
                            options.Error ??= CliLanguage.T("--ocr phải là mã ngôn ngữ Tesseract, ví dụ vie hoặc vie+eng.", "--ocr must be Tesseract language codes, e.g. vie or vie+eng.");
                    }
                    break;
                case "--overwrite":
                    options.Conflict = ConflictPolicy.Overwrite;
                    break;
                case "--skip":
                    options.Conflict = ConflictPolicy.Skip;
                    break;
                case "--json":
                    options.Json = true;
                    break;
                case "--quiet":
                    options.Quiet = true;
                    break;
                case "--move-originals":
                    options.MoveOriginals = true;
                    break;
                case "--keep-dates":
                    options.KeepDates = true;
                    break;
                case "--zip":
                    options.Error ??= CliLanguage.T("Tùy chọn '--zip' đã bỏ: mỗi tệp chỉ tạo ra một tệp Word, Excel hoặc PDF.",
                        "The '--zip' option is gone: each file becomes one Word, Excel or PDF file.");
                    break;
                case "--settle":
                    var settle = Value();
                    if (settle is not null)
                    {
                        if (double.TryParse(settle, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var s) && s >= 0)
                            options.SettleSeconds = s;
                        else
                            options.Error ??= CliLanguage.T("--settle phải là số giây.", "--settle must be a number of seconds.");
                    }
                    break;
                case "-h" or "--help":
                    options.Inputs.Insert(0, options.Command);
                    return options with { Command = "help" };
                default:
                    if (arg.StartsWith("--", StringComparison.Ordinal) || (arg.StartsWith('-') && arg.Length == 2))
                        options.Error ??= CliLanguage.T($"Tùy chọn không xác định '{arg}'.", $"Unknown option '{arg}'.");
                    else
                        options.Inputs.Add(arg);
                    break;
            }
        }

        options.Error ??= options.Command switch
        {
            "convert" when options.Inputs.Count == 0 => CliLanguage.T("Hãy chỉ định ít nhất một tệp hoặc thư mục cần chuyển đổi.", "Give at least one file or folder to convert."),
            "convert" or "watch" when options.To is null == (options.Preset is null) => CliLanguage.T("Dùng một trong hai: --to <định dạng> hoặc --preset <preset>.", "Use either --to <format> or --preset <preset>."),
            "watch" when options.Inputs.Count != 1 => CliLanguage.T("Hãy chỉ định đúng một thư mục cần theo dõi.", "Give exactly one folder to watch."),
            "watch" when options.Sort is not null => CliLanguage.T("--sort chỉ dùng được với 'tsufiles convert'.", "--sort only works with 'tsufiles convert'."),
            "engines" when options.Inputs.Count > 0 && options.Inputs[0].ToLowerInvariant() is not ("install" or "remove") =>
                CliLanguage.T($"Lệnh engines không xác định '{options.Inputs[0]}'. Dùng 'tsufiles engines', 'tsufiles engines install <id>' hoặc 'tsufiles engines remove <id>'.", $"Unknown engines command '{options.Inputs[0]}'. Use 'tsufiles engines', 'tsufiles engines install <id>' or 'tsufiles engines remove <id>'."),
            "engines" when options.Inputs.Count == 1 => CliLanguage.T($"Hãy chỉ định engine cần {options.Inputs[0].ToLowerInvariant()}, ví dụ 'tsufiles engines {options.Inputs[0].ToLowerInvariant()} tesseract'.", $"Give the engine to {options.Inputs[0].ToLowerInvariant()}, e.g. 'tsufiles engines {options.Inputs[0].ToLowerInvariant()} tesseract'."),
            "engines" when options.Inputs.Count > 2 => CliLanguage.T("Mỗi lần chỉ chỉ định một engine.", "Give one engine at a time."),
            _ => null,
        };
        return options;
    }
}
