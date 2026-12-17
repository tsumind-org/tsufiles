// Marks of recognized Vietnamese put right from the document's own text (Ocr/RecognizedAccents): the bold capitals of
// a 150 dpi scan lose their marks ("TÔ CHỨC", "PHÓ", "CU"), the body has the same words right.

using TsuFiles.Engines.Ocr;

namespace TsuFiles.Engines.Tests;

public class RecognizedAccentsTests
{
    /// <summary>A body that says "tổ chức", "tổ dân phố", "cộng đồng dân cư" and "lấy ý kiến" a few times.</summary>
    private static readonly string[] Body =
    [
        "a) Trưởng thôn, Tổ trưởng tổ dân phố triệu tập và chủ trì tổ chức cuộc họp",
        "của cộng đồng dân cư để Nhân dân bàn và quyết định",
        "b) Tổ bầu cử triệu tập và chủ trì cuộc họp của cộng đồng dân cư để bầu Trưởng thôn",
        "c) Trưởng Ban công tác Mặt trận ở thôn, tổ dân phố triệu tập và chủ trì cuộc họp",
        "d) phát phiếu lấy ý kiến của hộ gia đình; tổ chức lấy ý kiến của cộng đồng dân cư",
        "tổ chức hội nghị của tổ dân phố để lấy ý kiến",
    ];

    private static string[] Correct(params string[] lines)
    {
        var corrected = RecognizedAccents.Correct(lines.Select(l => (IReadOnlyList<string>)l.Split(' ')).ToList());
        return corrected.Select(l => string.Join(' ', l)).ToArray();
    }

    [Fact]
    public void A_heading_in_capitals_gets_the_marks_the_body_has()
    {
        var lines = Correct([.. Body, "TÔ CHỨC CUỘC HỌP CỦA CỘNG ĐÒNG DÂN CU;", "PHÁT PHIẾU LẪY Ý KIẾN CỦA TỎ DÂN PHÓ"]);

        Assert.Equal("TỔ CHỨC CUỘC HỌP CỦA CỘNG ĐỒNG DÂN CƯ;", lines[^2]);
        Assert.Equal("PHÁT PHIẾU LẤY Ý KIẾN CỦA TỔ DÂN PHỐ", lines[^1]);
    }

    [Fact]
    public void A_body_word_read_wrong_takes_the_form_its_pairs_have_and_keeps_its_case()
    {
        // Twice the body: the word as read is in the document too ("tô chức" once), the right form must be 4 times as common.
        var lines = Correct([.. Body, .. Body, "Tô chức, tô dân phô."]);

        Assert.Equal("Tổ chức, tổ dân phố.", lines[^1]);
    }

    [Fact]
    public void The_body_itself_stays_as_it_is()
    {
        Assert.Equal(Body, Correct(Body));
    }

    [Fact]
    public void Without_evidence_in_the_document_a_word_stays()
    {
        // "HÒA" never in the body: no candidate; "TÔ" beside words the body never pairs with it: no evidence.
        var lines = Correct([.. Body, "CỘNG HÒA XÃ HỘI", "TÔ MÀU"]);

        Assert.Equal("CỘNG HÒA XÃ HỘI", lines[^2]);
        Assert.Equal("TÔ MÀU", lines[^1]);
    }

    [Fact]
    public void A_form_the_body_uses_as_read_is_kept()
    {
        // "công dân" is a phrase of its own; "của cộng đồng" pulls "công" one way, "công dân" the other: it stays.
        var body = Body.Concat(["quyền của công dân", "công dân Việt Nam", "mọi công dân"]).ToArray();

        var lines = Correct([.. body, "ý kiến của công dân"]);

        Assert.Equal("ý kiến của công dân", lines[^1]);
    }

    [Fact]
    public void Numbers_and_codes_are_not_words()
    {
        var lines = Correct([.. Body, "Số: 59/2023/NĐ-CP ngày 14 tháng 8"]);

        Assert.Equal("Số: 59/2023/NĐ-CP ngày 14 tháng 8", lines[^1]);
    }

    [Theory]
    [InlineData("TỔ", "to")]
    [InlineData("Đường", "duong")]
    [InlineData("cư", "cu")]
    [InlineData("LẪY", "lay")]
    public void The_skeleton_drops_marks_and_reads_d_bar_as_d(string word, string skeleton) =>
        Assert.Equal(skeleton, RecognizedAccents.Skeleton(word));
}
