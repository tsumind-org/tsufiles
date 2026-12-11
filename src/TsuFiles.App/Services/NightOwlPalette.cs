// TsuFiles: kiểu giao diện "TsuFiles Cú đêm" (ADR-0003). Dùng chung khung điều khiển của Soft (Styles/Soft.axaml), chỉ thay
// bề mặt và màu nhấn. Từ tsumind-standards v5 (phiếu 20261121-STD50) mọi màu lấy từ token chuẩn nhúng lúc build
// (StandardTokens): nền đen tuyền / trắng + chữ + trạng thái của lớp nền chung, tím logo cú của bản sắc `files`
// (#A970FF Tối / #7C3AED Sáng, khoá theo ECOSYSTEM_IDENTITY 4.2.1). Màu nhấn cố định, không theo màu người dùng chọn.

using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace TsuFiles.App.Services;

internal static class NightOwlPalette
{
    /// <summary>Màu nhấn trên nền tối: token <c>primary</c> (Tối) của bản sắc files.</summary>
    public static string DarkAccent => StandardTokens.Raw("primary", isDark: true);

    /// <summary>Màu nhấn trên nền sáng: token <c>primary</c> (Sáng), chữ trắng trên nút đạt WCAG AA.</summary>
    public static string LightAccent => StandardTokens.Raw("primary", isDark: false);

    /// <summary>Nền trang tối: token <c>bg-base</c> (đen tuyền #0A0A0A).</summary>
    public static string DarkPage => StandardTokens.Raw("bg-base", isDark: true);

    /// <summary>Nền trang sáng: token <c>bg-base</c>.</summary>
    public static string LightPage => StandardTokens.Raw("bg-base", isDark: false);

    // Khóa tài nguyên Avalonia -> vai trò token (DESIGN_SYSTEM 1.1). Viền nút là ranh giới vùng tương tác nên dùng
    // `border-control` (>= 3:1), không dùng `border` trang trí.
    private static readonly (string Key, string Role)[] Surfaces =
    [
        ("PageBrush", "bg-base"),
        ("SurfaceBrush", "bg-surface"),
        ("SurfaceAltBrush", "bg-subtle"),
        ("SubtleBorderBrush", "border"),
        ("TextPrimaryBrush", "text-primary"),
        ("TextSecondaryBrush", "text-secondary"),
        ("DangerBrush", "danger"),
        ("SuccessBrush", "success"),
        ("WarningBrush", "warning"),
        ("ButtonBackground", "bg-surface"),
        ("ButtonBackgroundPointerOver", "bg-hover"),
        ("ButtonBackgroundPressed", "border"),
        ("ButtonBorderBrush", "border-control"),
        ("ButtonBorderBrushPointerOver", "border-control"),
        ("ButtonBorderBrushPressed", "border-control"),
    ];

    /// <summary>Màu nhấn của một biến thể.</summary>
    public static Color Accent(bool isDark) => StandardTokens.Color("primary", isDark);

    /// <summary>Ghi bề mặt + màu nhấn Cú đêm của một biến thể (sáng/tối) vào <paramref name="dictionary"/>.</summary>
    public static void Apply(IResourceDictionary dictionary, bool isDark, bool solidGlass = false)
    {
        foreach (var (key, role) in Surfaces)
            dictionary[key] = new SolidColorBrush(StandardTokens.Color(role, isDark));
        dictionary["DangerFaintBrush"] = new SolidColorBrush(StandardTokens.Color("danger", isDark), isDark ? 0.15 : 0.10);
        var accent = Accent(isDark);
        SoftPalette.ApplyAccent(dictionary, accent);
        ApplyPrimaryButton(dictionary, isDark);
        ApplyGlass(dictionary, isDark, solidGlass);
        // Chữ "màu nhấn đậm" (thẻ đang chọn, nhãn): token `accent` - đạt 4.5:1 trên cả 4 nền ở hai chế độ.
        dictionary["AccentStrongBrush"] = new SolidColorBrush(StandardTokens.Color("accent", isDark));
    }

    /// <summary>
    /// Nút chính theo DESIGN_SYSTEM 5.1: gradient dọc <c>primary-from</c> → <c>primary-to</c> (giữ nguyên khi rê chuột, nhấn),
    /// viền sáng trong 1px <c>app.button-edge</c>, bóng mềm <c>primary-shadow</c> (khoá <c>PrimaryShadow</c>, Soft.axaml dùng).
    /// </summary>
    internal static void ApplyPrimaryButton(IResourceDictionary dictionary, bool isDark)
    {
        var gradient = new LinearGradientBrush
        {
            StartPoint = new RelativePoint(0.5, 0, RelativeUnit.Relative),
            EndPoint = new RelativePoint(0.5, 1, RelativeUnit.Relative),
            GradientStops =
            {
                new GradientStop(StandardTokens.Color("primary-from", isDark), 0),
                new GradientStop(StandardTokens.Color("primary-to", isDark), 1),
            },
        };
        var edge = new SolidColorBrush(StandardTokens.AppColor("button-edge", isDark));
        foreach (var state in new[] { "", "PointerOver", "Pressed" })
        {
            dictionary["AccentButtonBackground" + state] = gradient;
            dictionary["AccentButtonBorderBrush" + state] = edge;
        }
        dictionary["PrimaryShadow"] = new BoxShadows(new BoxShadow
        {
            OffsetX = 0,
            OffsetY = 6,
            Blur = 14,
            Spread = 0,
            Color = StandardTokens.Color("primary-shadow", isDark),
        });
    }

    /// <summary>
    /// Kính nhẹ theo DESIGN_SYSTEM 5.1 - CHỈ menu thả và menu ngữ cảnh (Soft.axaml dùng <c>GlassBrush</c>, <c>GlassBorderBrush</c>).
    /// Màu <c>app.glass</c> và <c>glass-border</c> (đã trong suốt 0.82); <paramref name="solid"/> (tương phản cao, tắt hiệu ứng
    /// trong suốt của hệ điều hành) ⇒ nền đặc <c>bg-surface</c> + viền <c>border-control</c>. Avalonia không làm mờ nội dung phía sau
    /// trong cùng cửa sổ nên chỉ có lớp phủ trong suốt + viền, không có blur (<c>glass-blur</c> chưa dùng).
    /// </summary>
    internal static void ApplyGlass(IResourceDictionary dictionary, bool isDark, bool solid)
    {
        dictionary["GlassBrush"] = new SolidColorBrush(solid
            ? StandardTokens.Color("bg-surface", isDark)
            : StandardTokens.AppColor("glass", isDark));
        dictionary["GlassBorderBrush"] = new SolidColorBrush(solid
            ? StandardTokens.Color("border-control", isDark)
            : StandardTokens.AppColor("glass-border", isDark));
        dictionary["GlassShadow"] = new BoxShadows(new BoxShadow
        {
            OffsetX = 0,
            OffsetY = 8,
            Blur = 24,
            Color = Color.FromArgb(isDark ? (byte)0x99 : (byte)0x33, 0, 0, 0),
        });
    }

    /// <summary>Bo góc của app (DESIGN_SYSTEM 5.1, <c>app.radius</c>): nút và ô nhập 10, thẻ và hộp thoại 14; không theo độ mềm người dùng chọn.</summary>
    public static void ApplyAppRadius(IResourceDictionary res)
    {
        var control = StandardTokens.AppRadius("control");
        var card = StandardTokens.AppRadius("lg");
        res["SoftRadius"] = new CornerRadius(card);
        res["SoftRadiusLarge"] = new CornerRadius(card);
        res["SoftRadiusSmall"] = new CornerRadius(control);
        res["ControlCornerRadius"] = new CornerRadius(control);
        res["OverlayCornerRadius"] = new CornerRadius(card);
        res["SoftRadiusPill"] = new CornerRadius(control);
    }
}
