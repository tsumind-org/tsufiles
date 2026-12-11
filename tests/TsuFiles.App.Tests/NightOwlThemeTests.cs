// TsuFiles: kiểu giao diện "TsuFiles Cú đêm" (ADR-0003) - bề mặt đen tuyền + tím của logo, màu nhấn cố định, đủ tương
// phản, mặc định cho bản cài mới và không đổi lựa chọn của người đã cài.

using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Styling;
using TsuFiles.App.Services;
using TsuFiles.App.ViewModels;
using TsuFiles.App.ViewModels.Pages;
using TsuFiles.App.Views;
using TsuFiles.App.Views.Pages;
using TsuFiles.Core.Localization;
using TsuFiles.Core.Platform;
using TsuFiles.Core.Settings;

namespace TsuFiles.App.Tests;

public class NightOwlThemeTests
{
    private static SolidColorBrush Resolve(string key, ThemeVariant variant)
    {
        var window = new Window();
        Assert.True(window.TryFindResource(key, variant, out var value), $"{key} ({variant})");
        return Assert.IsType<SolidColorBrush>(value);
    }

    [AvaloniaFact]
    public void Night_owl_is_pitch_black_with_the_owl_purple_whatever_accent_was_picked()
    {
        TestServices.EnsureInitialized("en");
        var theme = AppHost.Get<ThemeService>();
        try
        {
            theme.Apply(new ThemeSettings { Style = ThemeStyle.NightOwl, Accent = "#1D9E75", PresetKey = "mint" }, "en");
            Assert.True(theme.IsNightOwl);
            Assert.False(theme.IsMaterialYou);
            Assert.Equal(Color.Parse(NightOwlPalette.DarkPage), Resolve("PageBrush", ThemeVariant.Dark).Color);
            Assert.Equal(Color.Parse(NightOwlPalette.DarkAccent), Resolve("AccentBrush", ThemeVariant.Dark).Color);
            Assert.Equal(Color.Parse(NightOwlPalette.LightAccent), Resolve("AccentBrush", ThemeVariant.Light).Color);
        }
        finally
        {
            theme.Apply(new ThemeSettings(), "en");
        }
    }

    [AvaloniaFact]
    public void Night_owl_text_and_accent_labels_meet_wcag_aa_in_both_variants()
    {
        TestServices.EnsureInitialized("en");
        var theme = AppHost.Get<ThemeService>();
        try
        {
            theme.Apply(new ThemeSettings { Style = ThemeStyle.NightOwl }, "en");
            foreach (var variant in new[] { ThemeVariant.Light, ThemeVariant.Dark })
            {
                var page = Resolve("PageBrush", variant).Color;
                var surface = Resolve("SurfaceBrush", variant).Color;
                foreach (var background in new[] { page, surface })
                {
                    Assert.True(SoftPalette.ContrastRatio(Resolve("TextPrimaryBrush", variant).Color, background) >= 7, $"text {variant}");
                    Assert.True(SoftPalette.ContrastRatio(Resolve("TextSecondaryBrush", variant).Color, background) >= 4.5, $"secondary {variant}");
                }
                var accent = Resolve("AccentBrush", variant).Color;
                foreach (var background in new[] { page, surface })
                {
                    Assert.True(SoftPalette.ContrastRatio(accent, background) >= 4.5, $"accent text {variant}");
                    Assert.True(SoftPalette.ContrastRatio(Resolve("AccentStrongBrush", variant).Color, background) >= 4.5, $"strong {variant}");
                }
                Assert.True(SoftPalette.ContrastRatio(Resolve("OnAccentBrush", variant).Color, accent) >= 4.5, $"on-accent {variant}");
                Assert.Equal(surface, Resolve("ButtonBackground", variant).Color);
            }
        }
        finally
        {
            theme.Apply(new ThemeSettings(), "en");
        }
    }

    [AvaloniaFact]
    public void Theme_json_colours_still_override_night_owl()
    {
        TestServices.EnsureInitialized("en");
        var theme = AppHost.Get<ThemeService>();
        try
        {
            var custom = new CustomTheme { Dark = new Dictionary<string, string> { ["page"] = "#101820" } };
            theme.Apply(new ThemeSettings { Style = ThemeStyle.NightOwl }, "en", custom);
            Assert.Equal(Color.Parse("#101820"), Resolve("PageBrush", ThemeVariant.Dark).Color);
        }
        finally
        {
            theme.Apply(new ThemeSettings(), "en");
        }
    }

    [Fact]
    public void A_new_install_follows_the_system_and_an_existing_one_keeps_its_choices()
    {
        var fresh = Directory.CreateTempSubdirectory("tsufiles-owl-").FullName;
        var existing = Directory.CreateTempSubdirectory("tsufiles-owl-").FullName;
        var legacy = Directory.CreateTempSubdirectory("tsufiles-owl-").FullName;
        try
        {
            // Bản cài mới = Cú đêm, sáng/tối theo hệ điều hành; ngôn ngữ luôn tiếng Việt (ADR-0021).
            var store = new UserDataStore(fresh);
            store.Load();
            Assert.Equal(ThemeStyle.NightOwl, store.Settings.Theme.Style);
            Assert.Equal(ThemeMode.System, store.Settings.Theme.Mode);
            Assert.Equal("vi", store.Settings.Language);

            // Máy đã cài 2.4.x: settings.json ghi rõ lựa chọn (kể cả mặc định cũ vi + Tối) ⇒ giữ nguyên.
            File.WriteAllText(Path.Combine(existing, "settings.json"),
                """{ "language": "vi", "theme": { "style": "NightOwl", "mode": "Dark" } }""");
            var old = new UserDataStore(existing);
            old.Load();
            Assert.Equal(ThemeStyle.NightOwl, old.Settings.Theme.Style);
            Assert.Equal(ThemeMode.Dark, old.Settings.Theme.Mode);
            Assert.Equal("vi", old.Settings.Language);

            // settings.json thiếu trường: giữ giao diện và ngôn ngữ người dùng vẫn thấy (Soft, tiếng Việt), không đổi đột ngột.
            File.WriteAllText(Path.Combine(legacy, "settings.json"), """{ "theme": { "style": "Soft", "mode": "System" } }""");
            var older = new UserDataStore(legacy);
            older.Load();
            Assert.Equal(ThemeStyle.Soft, older.Settings.Theme.Style);
            Assert.Equal(ThemeMode.System, older.Settings.Theme.Mode);
            Assert.Equal("vi", older.Settings.Language);
        }
        finally
        {
            Directory.Delete(fresh, true);
            Directory.Delete(existing, true);
            Directory.Delete(legacy, true);
        }
    }

    // PRODUCT_POLICY mục 1.4: chế độ Hệ thống ⇒ ứng dụng không ghim biến thể (đi theo hệ điều hành, đổi ngay khi hệ điều
    // hành đổi) và mỗi biến thể hệ thống sáng/tối nhận đúng bảng màu Cú đêm.
    [AvaloniaFact]
    public void System_mode_follows_the_os_light_or_dark_with_the_night_owl_palette()
    {
        TestServices.EnsureInitialized("en");
        var theme = AppHost.Get<ThemeService>();
        var app = Avalonia.Application.Current!;
        try
        {
            theme.Apply(new ThemeSettings { Style = ThemeStyle.NightOwl, Mode = ThemeMode.System }, "en");
            Assert.Equal(ThemeVariant.Default, app.RequestedThemeVariant);
            foreach (var (os, page, accent) in new[]
                     {
                         (ThemeVariant.Light, NightOwlPalette.LightPage, NightOwlPalette.LightAccent),
                         (ThemeVariant.Dark, NightOwlPalette.DarkPage, NightOwlPalette.DarkAccent),
                     })
            {
                // Hệ điều hành báo sáng/tối: một cửa sổ đặt đúng biến thể đó thay cho cài đặt của nền tảng.
                var window = new Window { RequestedThemeVariant = os };
                Assert.Equal(os, window.ActualThemeVariant);
                Assert.True(window.TryFindResource("PageBrush", window.ActualThemeVariant, out var pageBrush));
                Assert.Equal(Color.Parse(page), Assert.IsType<SolidColorBrush>(pageBrush).Color);
                Assert.True(window.TryFindResource("AccentBrush", window.ActualThemeVariant, out var accentBrush));
                Assert.Equal(Color.Parse(accent), Assert.IsType<SolidColorBrush>(accentBrush).Color);
            }
        }
        finally
        {
            theme.Apply(new ThemeSettings(), "en");
        }
    }

    [AvaloniaFact]
    public void Theme_page_offers_night_owl_and_hides_the_accent_picker_for_it()
    {
        TestServices.EnsureInitialized("en");
        var directory = Directory.CreateTempSubdirectory("tsufiles-owl-vm-").FullName;
        var store = new UserDataStore(directory);
        store.Load();
        try
        {
            var vm = new ThemePageViewModel(store, AppHost.Get<ILocalizer>(), AppHost.Get<IPlatformServices>());
            Assert.Contains(vm.Styles, s => s.Value == ThemeStyle.NightOwl && s.Label == "TsuFiles Night Owl");
            Assert.True(vm.IsNightOwl);
            Assert.False(vm.AccentIsCustomizable);

            vm.SetStyleCommand.Execute(ThemeStyle.Soft);
            Assert.True(vm.IsSoft);
            Assert.True(vm.AccentIsCustomizable);
            Assert.Equal(ThemeStyle.Soft, store.Settings.Theme.Style);

            vm.SetStyleCommand.Execute(ThemeStyle.NightOwl);
            Assert.Equal(ThemeStyle.NightOwl, store.Settings.Theme.Style);
        }
        finally
        {
            AppHost.Get<ThemeService>().Apply(new ThemeSettings(), "en");
            Directory.Delete(directory, true);
        }
    }

    // Ảnh chụp cửa sổ chính như người dùng mới thấy (Cú đêm tối) cho README và website:
    // bin/.../screenshots/readme-<trang>-<ngôn ngữ>.png, chép sang assets/screenshots/ (xem assets/screenshots/README.md).
    [AvaloniaTheory]
    [InlineData("home", "en")]
    [InlineData("home", "vi")]
    [InlineData("toolbar", "en")]
    [InlineData("toolbar", "vi")]
    public void Main_window_renders_in_night_owl_dark_for_the_readme(string page, string language)
    {
        TestServices.EnsureInitialized(language);
        var store = AppHost.Get<UserDataStore>();
        var previous = store.Settings.Theme;
        var theme = AppHost.Get<ThemeService>();
        store.Settings.Theme = new ThemeSettings { Style = ThemeStyle.NightOwl, Mode = ThemeMode.Dark };
        theme.Apply(store.Settings.Theme, language);
        using var vm = new MainWindowViewModel(AppHost.Services, AppHost.Get<ILocalizer>(), AppHost.Get<UpdateService>(), store);
        vm.Navigate(page);
        var window = new MainWindow { DataContext = vm, Width = 1080, Height = 720 };
        window.Show();
        try
        {
            RenderTests.Pump();
            Assert.Equal(ThemeVariant.Dark, window.ActualThemeVariant);
            RenderTests.Save(window, $"readme-{page}-{language}.png");
        }
        finally
        {
            window.Close();
            store.Settings.Theme = previous;
            theme.Apply(previous, "en");
            TestServices.EnsureInitialized("en");
        }
    }

    // Chụp trang Giao diện ở Cú đêm tối (bin/.../screenshots/night-owl-theme-page.png) và kiểm nền trang là đen tuyền.
    [AvaloniaFact]
    public void Theme_page_renders_in_night_owl_dark()
    {
        TestServices.EnsureInitialized("vi");
        var directory = Directory.CreateTempSubdirectory("tsufiles-owl-shot-").FullName;
        var store = new UserDataStore(directory);
        store.Load();
        // Bản cài mới theo hệ thống (PRODUCT_POLICY mục 1); ảnh này ghim chế độ Tối.
        store.Settings.Theme.Mode = ThemeMode.Dark;
        var theme = AppHost.Get<ThemeService>();
        theme.Apply(store.Settings.Theme, "vi");
        var vm = new ThemePageViewModel(store, AppHost.Get<ILocalizer>(), AppHost.Get<IPlatformServices>());
        var window = new Window
        {
            Width = 1100,
            Height = 800,
            Background = Resolve("PageBrush", ThemeVariant.Dark),
            Content = new ThemePage { DataContext = vm },
        };
        window.Show();
        try
        {
            RenderTests.Pump();
            using var frame = window.CaptureRenderedFrame()!;
            var path = Path.Combine(TestServices.ScreenshotDirectory, "night-owl-theme-page.png");
            using (var stream = File.Create(path))
                frame.Save(stream, new Avalonia.Media.Imaging.PngBitmapEncoderOptions());
            Assert.True(File.Exists(path));
            Assert.Equal(ThemeVariant.Dark, window.ActualThemeVariant);
        }
        finally
        {
            window.Close();
            theme.Apply(new ThemeSettings(), "en");
            TestServices.EnsureInitialized("en");
            Directory.Delete(directory, true);
        }
    }

    private static double Contrast(Color a, Color b)
    {
        static double L(Color c)
        {
            static double Ch(byte v) { var x = v / 255.0; return x <= 0.03928 ? x / 12.92 : Math.Pow((x + 0.055) / 1.055, 2.4); }
            return 0.2126 * Ch(c.R) + 0.7152 * Ch(c.G) + 0.0722 * Ch(c.B);
        }
        var (hi, lo) = L(a) > L(b) ? (L(a), L(b)) : (L(b), L(a));
        return (hi + 0.05) / (lo + 0.05);
    }

    // HD-0146 (DESIGN_SYSTEM 5.1): nút chính gradient dọc primary-from → primary-to, giữ nguyên khi rê/nhấn, chữ đọc được trên cả hai đầu.
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void Night_owl_primary_button_is_the_token_gradient_with_edge_and_shadow(bool isDark)
    {
        TestServices.EnsureInitialized("en");
        var theme = AppHost.Get<ThemeService>();
        var variant = isDark ? ThemeVariant.Dark : ThemeVariant.Light;
        try
        {
            theme.Apply(new ThemeSettings { Style = ThemeStyle.NightOwl }, "en");
            var window = new Window();
            var from = StandardTokens.Color("primary-from", isDark);
            var to = StandardTokens.Color("primary-to", isDark);
            foreach (var state in new[] { "", "PointerOver", "Pressed" })
            {
                Assert.True(window.TryFindResource("AccentButtonBackground" + state, variant, out var fill));
                var gradient = Assert.IsType<LinearGradientBrush>(fill);
                Assert.Equal(2, gradient.GradientStops.Count);
                Assert.Equal(from, gradient.GradientStops[0].Color);
                Assert.Equal(to, gradient.GradientStops[1].Color);
                Assert.Equal(0, gradient.StartPoint.Point.X - gradient.EndPoint.Point.X);
                Assert.True(window.TryFindResource("AccentButtonBorderBrush" + state, variant, out var edge));
                Assert.Equal(StandardTokens.AppColor("button-edge", isDark), Assert.IsType<SolidColorBrush>(edge).Color);
            }
            var label = Resolve("OnAccentBrush", variant).Color;
            Assert.True(Contrast(label, from) >= 4.5, $"chữ trên primary-from {Contrast(label, from):0.00}");
            Assert.True(Contrast(label, to) >= 4.5, $"chữ trên primary-to {Contrast(label, to):0.00}");
            Assert.True(window.TryFindResource("PrimaryShadow", variant, out var shadow));
            var s = Assert.IsType<BoxShadows>(shadow)[0];
            Assert.Equal((6, 14), (s.OffsetY, s.Blur));
            Assert.Equal(StandardTokens.Color("primary-shadow", isDark), s.Color);
        }
        finally
        {
            theme.Apply(new ThemeSettings(), "en");
        }
    }

    // app.radius: nút và ô nhập 10, thẻ và hộp thoại 14; thanh độ mềm của người dùng không đổi được ở Cú đêm.
    [AvaloniaFact]
    public void Night_owl_uses_the_app_radius_whatever_softness_was_saved()
    {
        TestServices.EnsureInitialized("en");
        var theme = AppHost.Get<ThemeService>();
        try
        {
            theme.Apply(new ThemeSettings { Style = ThemeStyle.NightOwl, CornerRadius = 4 }, "en");
            var window = new Window();
            CornerRadius Get(string key) { Assert.True(window.TryFindResource(key, out var v)); return Assert.IsType<CornerRadius>(v); }
            Assert.Equal(new CornerRadius(10), Get("SoftRadiusPill"));
            Assert.Equal(new CornerRadius(10), Get("SoftRadiusSmall"));
            Assert.Equal(new CornerRadius(14), Get("SoftRadius"));
            Assert.Equal(new CornerRadius(14), Get("OverlayCornerRadius"));
        }
        finally
        {
            theme.Apply(new ThemeSettings(), "en");
        }
    }
}
