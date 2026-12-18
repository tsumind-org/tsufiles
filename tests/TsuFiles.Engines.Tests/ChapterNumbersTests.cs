// Chapter numbers of a recognized decree put right from their order (Ocr/ChapterNumbers): a 150 dpi scan loses the
// thin bars of "II" after "Chương" or reads "III" as "HI".

using TsuFiles.Engines.Ocr;

namespace TsuFiles.Engines.Tests;

public class ChapterNumbersTests
{
    private static List<IReadOnlyList<string>> Lines(params string[] lines) =>
        [.. lines.Select(l => (IReadOnlyList<string>)l.Split(' ', StringSplitOptions.RemoveEmptyEntries))];

    [Fact]
    public void A_lost_or_garbled_number_takes_the_number_of_its_place()
    {
        var lines = Lines(
            "Chương I", "NHỮNG QUY ĐỊNH CHUNG", "Điều 1. Phạm vi điều chỉnh",
            "Chương", "TỔ CHỨC CUỘC HỌP",
            "Chương HI", "TỔ CHỨC VÀ HOẠT ĐỘNG",
            "Chương trình công tác gồm các nội dung cơ bản", // a sentence, not a heading
            "Chương IV", "Ñ Chương V ì");

        var fixes = ChapterNumbers.Find(lines);

        Assert.Equal([new ChapterNumbers.Fix(3, 0, "II", Replace: false), new ChapterNumbers.Fix(5, 0, "III", Replace: true)], fixes);
    }

    [Fact]
    public void Numbers_out_of_order_or_too_few_change_nothing()
    {
        // A part of a document that starts at chapter III: its numbers are not their places.
        Assert.Empty(ChapterNumbers.Find(Lines("Chương III", "Chương", "Chương V")));
        // One number read right is too little to go by.
        Assert.Empty(ChapterNumbers.Find(Lines("Chương I", "Chương", "Chương HI")));
        // "Chương" in a sentence is no heading.
        Assert.Empty(ChapterNumbers.Find(Lines("Chương I", "Chương II", "theo quy định tại Chương")));
    }

    [Theory]
    [InlineData(1, "I")]
    [InlineData(4, "IV")]
    [InlineData(9, "IX")]
    [InlineData(14, "XIV")]
    public void Roman_numbers(int n, string roman)
    {
        Assert.Equal(roman, ChapterNumbers.Roman(n));
        Assert.True(ChapterNumbers.IsRoman(roman));
    }
}
