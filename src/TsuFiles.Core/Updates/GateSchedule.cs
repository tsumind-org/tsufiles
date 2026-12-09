// TsuFiles (Phase REL1 R2, APP_INTEGRITY.md 2.2): lịch kiểm bản kê và trạng thái khoá - thuần logic, đồng hồ tiêm vào (test).

namespace TsuFiles.Core.Updates;

/// <summary>
/// - Kiểm khi mở; mỗi <see cref="Period"/>; khi cửa sổ được kích hoạt lại sau ≥ <see cref="ReactivateAfter"/> ở nền.
/// - Không chạy hai lượt kiểm chồng nhau; đã khoá thì thôi kiểm (khoá một chiều trong phiên).
/// - Đang chuyển đổi tệp ⇒ GIỮ quyết định khoá, chỉ hiện modal khi hàng đợi xong (không cắt ngang tệp đang ghi).
/// </summary>
public sealed class GateSchedule(Func<DateTimeOffset> clock)
{
    public static readonly TimeSpan Period = TimeSpan.FromHours(6);

    public static readonly TimeSpan ReactivateAfter = TimeSpan.FromMinutes(30);

    private DateTimeOffset? _deactivatedAt;
    private bool _checking;

    /// <summary>Quyết định khoá đã nhận (có thể chưa hiện vì đang bận).</summary>
    public GateDecision? Lock { get; private set; }

    /// <summary>Modal đã hiện (hoặc đã yêu cầu hiện).</summary>
    public bool Shown { get; private set; }

    public bool IsLocked => Lock is not null;

    /// <summary>Cửa sổ mất focus / ẩn xuống khay.</summary>
    public void Deactivated() => _deactivatedAt ??= clock();

    /// <returns>true nếu đã ở nền đủ lâu ⇒ nên kiểm lại.</returns>
    public bool Activated()
    {
        var since = _deactivatedAt;
        _deactivatedAt = null;
        return since is { } t && clock() - t >= ReactivateAfter;
    }

    /// <summary>Bắt đầu một lượt kiểm; false = đang có lượt khác, hoặc đã khoá ⇒ bỏ qua.</summary>
    public bool TryBeginCheck()
    {
        if (_checking || IsLocked)
            return false;
        _checking = true;
        return true;
    }

    /// <returns>Quyết định cần hiện modal NGAY; null nếu không khoá, đã hiện, hoặc đang bận (chờ <see cref="Idle"/>).</returns>
    public GateDecision? EndCheck(GateDecision? decision, bool busy)
    {
        _checking = false;
        if (decision is { IsLocked: true } && Lock is null)
            Lock = decision;
        return busy ? null : TakePending();
    }

    /// <summary>Hàng đợi chuyển đổi vừa xong: trả quyết định khoá đang chờ (nếu có) để hiện modal.</summary>
    public GateDecision? Idle() => TakePending();

    private GateDecision? TakePending()
    {
        if (Lock is null || Shown)
            return null;
        Shown = true;
        return Lock;
    }
}

/// <summary>
/// Nguyên văn modal khoá (chỉ tiếng Việt, ADR-0021) - chép ĐÚNG từ <c>.standards/docs/APP_INTEGRITY.md</c> mục 2.2 (test đối
/// chiếu từng chữ). <c>{0}</c> = bản mới, <c>{1}</c> = bản đang chạy.
/// </summary>
public static class UpdateRequiredText
{
    public const string Title = "Cần cập nhật ứng dụng";

    public const string BodyFormat =
        "Đã có phiên bản {0}. Để bảo vệ an toàn cho bạn và hệ thống, phiên bản {1} không còn được sử dụng. Vui lòng cập nhật lên phiên bản mới nhất.";

    public const string Primary = "Cập nhật ngay";

    public const string Secondary = "Xuất dữ liệu";

    /// <summary>Nhãn trợ năng của huy hiệu (2.6), nguyên văn.</summary>
    public const string BadgeWarning = "Có phiên bản mới - cần cập nhật";

    public const string BadgeCritical = "Đã cũ nhiều phiên bản - cần cập nhật ngay";

    public static string Body(ReleaseVersion? latest, ReleaseVersion? current) =>
        string.Format(System.Globalization.CultureInfo.InvariantCulture, BodyFormat, latest?.Text ?? "mới nhất", current?.Text ?? "?");

    public static string? BadgeLabel(BadgeLevel level) => level switch
    {
        BadgeLevel.Warning => BadgeWarning,
        BadgeLevel.Critical => BadgeCritical,
        _ => null,
    };
}
