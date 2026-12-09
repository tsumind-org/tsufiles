// TsuFiles (Phase REL1 R2b, APP_INTEGRITY.md 2.6): huy hiệu "bản cũ" trên nút thanh tác vụ - ITaskbarList3::SetOverlayIcon
// với ico/badge-update-<mức>.ico của bộ quy ước, chuỗi mô tả = nhãn trợ năng (trình đọc màn hình đọc nó cùng tên nút).

using System.Buffers.Binary;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace TsuFiles.Platform.Windows;

public static partial class TaskbarOverlay
{
    private static readonly Guid CLSID_TaskbarList = new("56FDF344-FD6D-11D0-958A-006097C9A090");
    private const int SM_CXSMICON = 49;
    private const uint IconVersion = 0x00030000;
    private const uint MSGFLT_ALLOW = 1;

    private static ITaskbarList3? _taskbar;
    private static uint _buttonCreated;

    /// <summary>Thông điệp "nút thanh tác vụ của cửa sổ này vừa được tạo" (số do Windows cấp lúc chạy).</summary>
    [SupportedOSPlatform("windows")]
    public static bool IsButtonCreated(uint message) => ButtonCreated() is var created and not 0 && message == created;

    /// <summary>TsuFiles chạy quyền quản trị, Explorer thì không: UIPI chặn thông điệp trên nếu cửa sổ không cho phép.</summary>
    [SupportedOSPlatform("windows")]
    public static bool AllowButtonCreated(nint hwnd) =>
        hwnd != 0 && ButtonCreated() is var created and not 0 && ChangeWindowMessageFilterEx(hwnd, created, MSGFLT_ALLOW, 0);

    private static uint ButtonCreated() =>
        _buttonCreated != 0 ? _buttonCreated : _buttonCreated = RegisterWindowMessage("TaskbarButtonCreated");

    /// <summary>
    /// Đặt (hoặc gỡ, khi <paramref name="ico"/> null) huy hiệu trên nút thanh tác vụ của cửa sổ. False khi Windows không nhận
    /// (Explorer chưa chạy, cửa sổ chưa có nút) - huy hiệu chỉ là chỉ báo, lỗi không được làm hỏng gì khác.
    /// </summary>
    [SupportedOSPlatform("windows")]
    public static bool Set(nint hwnd, byte[]? ico, string? description)
    {
        if (hwnd == 0)
            return false;
        try
        {
            var taskbar = Taskbar();
            if (ico is null)
                return taskbar.SetOverlayIcon(hwnd, 0, null) >= 0;
            var size = SmallIconSize(hwnd);
            var image = IconDirectory.Pick(ico, size);
            if (image.IsEmpty)
                return false;
            var icon = CreateIcon(image.Span, size);
            if (icon == 0)
                return false;
            try
            {
                // Thanh tác vụ giữ bản sao riêng của biểu tượng: huỷ ngay sau khi đặt (tài liệu SetOverlayIcon).
                return taskbar.SetOverlayIcon(hwnd, icon, description) >= 0;
            }
            finally
            {
                DestroyIcon(icon);
            }
        }
        // HRESULT lỗi của COM thành nhiều loại ngoại lệ (.NET đổi E_NOTIMPL, E_ACCESSDENIED... sang loại riêng): bắt hết.
        catch (Exception)
        {
            return false;
        }
    }

    [SupportedOSPlatform("windows")]
    private static ITaskbarList3 Taskbar()
    {
        if (_taskbar is { } existing)
            return existing;
        var taskbar = (ITaskbarList3)Activator.CreateInstance(Type.GetTypeFromCLSID(CLSID_TaskbarList, throwOnError: true)!)!;
        Marshal.ThrowExceptionForHR(taskbar.HrInit());
        return _taskbar = taskbar;
    }

    /// <summary>Cỡ biểu tượng nhỏ theo DPI của cửa sổ (16 px ở 100 %, 24 ở 150 %...).</summary>
    private static int SmallIconSize(nint hwnd)
    {
        try
        {
            var dpi = GetDpiForWindow(hwnd);
            if (dpi > 0 && GetSystemMetricsForDpi(SM_CXSMICON, dpi) is var size and > 0)
                return size;
        }
        catch (EntryPointNotFoundException)
        {
        }
        return 16;
    }

    private static unsafe nint CreateIcon(ReadOnlySpan<byte> image, int size)
    {
        fixed (byte* bits = image)
            return CreateIconFromResourceEx(bits, (uint)image.Length, 1, IconVersion, size, size, 0);
    }

    [LibraryImport("user32.dll", EntryPoint = "RegisterWindowMessageW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial uint RegisterWindowMessage(string name);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool ChangeWindowMessageFilterEx(nint hwnd, uint message, uint action, nint filterStatus);

    [LibraryImport("user32.dll")]
    private static partial uint GetDpiForWindow(nint hwnd);

    [LibraryImport("user32.dll")]
    private static partial int GetSystemMetricsForDpi(int index, uint dpi);

    [LibraryImport("user32.dll", SetLastError = true)]
    private static unsafe partial nint CreateIconFromResourceEx(byte* bits, uint size, int icon, uint version, int cx, int cy, uint flags);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DestroyIcon(nint icon);

    // ITaskbarList → ITaskbarList2 → ITaskbarList3 gộp vào một giao diện (ComImport không kế thừa vtable): đúng thứ tự khe.
    [ComImport, Guid("EA1AFB91-9E28-4B86-90E9-9E9F8A5EEFAF"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface ITaskbarList3
    {
        [PreserveSig] int HrInit();
        [PreserveSig] int AddTab(nint hwnd);
        [PreserveSig] int DeleteTab(nint hwnd);
        [PreserveSig] int ActivateTab(nint hwnd);
        [PreserveSig] int SetActiveAlt(nint hwnd);
        [PreserveSig] int MarkFullscreenWindow(nint hwnd, [MarshalAs(UnmanagedType.Bool)] bool fullscreen);
        [PreserveSig] int SetProgressValue(nint hwnd, ulong completed, ulong total);
        [PreserveSig] int SetProgressState(nint hwnd, int flags);
        [PreserveSig] int RegisterTab(nint tab, nint mdi);
        [PreserveSig] int UnregisterTab(nint tab);
        [PreserveSig] int SetTabOrder(nint tab, nint insertBefore);
        [PreserveSig] int SetTabActive(nint tab, nint mdi, uint reserved);
        [PreserveSig] int ThumbBarAddButtons(nint hwnd, uint count, nint buttons);
        [PreserveSig] int ThumbBarUpdateButtons(nint hwnd, uint count, nint buttons);
        [PreserveSig] int ThumbBarSetImageList(nint hwnd, nint imageList);
        [PreserveSig] int SetOverlayIcon(nint hwnd, nint icon, [MarshalAs(UnmanagedType.LPWStr)] string? description);
        [PreserveSig] int SetThumbnailTooltip(nint hwnd, [MarshalAs(UnmanagedType.LPWStr)] string? tip);
        [PreserveSig] int SetThumbnailClip(nint hwnd, nint clip);
    }
}

/// <summary>Đọc thư mục ảnh của tệp <c>.ico</c> (ICONDIR + ICONDIRENTRY, ảnh PNG hoặc DIB nhúng).</summary>
public static class IconDirectory
{
    /// <summary>
    /// Ảnh nhỏ nhất có cạnh ≥ <paramref name="size"/>, không có thì ảnh lớn nhất; rỗng khi tệp sai khuôn (mọi độ dài, vị
    /// trí đều kiểm trong giới hạn tệp).
    /// </summary>
    public static ReadOnlyMemory<byte> Pick(byte[] ico, int size)
    {
        ArgumentNullException.ThrowIfNull(ico);
        if (ico.Length < 6 || BinaryPrimitives.ReadUInt16LittleEndian(ico.AsSpan(0)) != 0
            || BinaryPrimitives.ReadUInt16LittleEndian(ico.AsSpan(2)) != 1)
            return ReadOnlyMemory<byte>.Empty;
        int count = BinaryPrimitives.ReadUInt16LittleEndian(ico.AsSpan(4));
        if (ico.Length < 6 + (16 * count))
            return ReadOnlyMemory<byte>.Empty;
        var best = -1;
        var bestEdge = 0;
        for (var i = 0; i < count; i++)
        {
            var entry = ico.AsSpan(6 + (16 * i), 16);
            var edge = entry[0] == 0 ? 256 : entry[0];
            var length = BinaryPrimitives.ReadUInt32LittleEndian(entry[8..]);
            var offset = BinaryPrimitives.ReadUInt32LittleEndian(entry[12..]);
            if (length == 0 || offset > (uint)ico.Length || length > (uint)ico.Length - offset)
                continue;
            var better = best < 0
                         || (edge >= size && (bestEdge < size || edge < bestEdge))
                         || (edge < size && bestEdge < size && edge > bestEdge);
            if (better)
            {
                best = i;
                bestEdge = edge;
            }
        }
        if (best < 0)
            return ReadOnlyMemory<byte>.Empty;
        var chosen = ico.AsSpan(6 + (16 * best), 16);
        return ico.AsMemory((int)BinaryPrimitives.ReadUInt32LittleEndian(chosen[12..]),
            (int)BinaryPrimitives.ReadUInt32LittleEndian(chosen[8..]));
    }
}
