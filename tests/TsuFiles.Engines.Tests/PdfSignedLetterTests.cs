// PDF → DOCX of signed administrative documents, measured on real ones (phiếu TG7): the number and the day stamped as
// fields become text, footnotes and page numbers become Word's own, tables whose sides are drawn in short pieces are
// tables, a page that starts lower than the others stays there, headings keep the line breaks of their writer, and a
// document made with an older Word breaks its justified lines the way that Word did. The PDFs are drawn here.

using System.Globalization;
using System.IO.Compression;
using System.Text;
using PdfSharp.Pdf;
using PdfSharp.Pdf.IO;
using TsuFiles.Core.Conversion;
using TsuFiles.Core.Presets;
using TsuFiles.Engines.Hwp.Hwpx;
using TsuFiles.Engines.Pdf;
using static TsuFiles.Engines.Tests.DocxAssert;

namespace TsuFiles.Engines.Tests;

public class PdfSignedLetterTests(EngineFixture fx) : IClassFixture<EngineFixture>
{
    private const string Text = "The office asks every unit to review the list of its officers and to register them for the training course "
                                + "before the date given below, and to report the result to the provincial committee in time.";

    private HDocument Read(string path) => PdfDocumentReader.ReadLayout(path, Path.Combine(fx.NewFolder(), "media"));

    private async Task<string> ConvertAsync(string input)
    {
        var job = await fx.ConvertAsync([input], new Preset { TargetFormat = "docx", Pdf = { WordLayout = PdfWordLayout.Flowing, AutoOcr = false } });
        Assert.True(job.State == JobState.Completed, string.Join("; ", job.Files.Select(f => $"{f.ErrorKey} {f.ErrorDetail}")));
        return job.Outputs.Single();
    }

    private string Save(PdfBuilder pdf) => pdf.Save(Path.Combine(fx.NewFolder(), "letter.pdf"));

    private static List<HParagraph> All(HDocument document) => Paragraphs(document.Sections.SelectMany(s => s.Blocks)).ToList();

    private static HParagraph Find(HDocument document, string text) => Assert.Single(All(document), p => TextOf(p).Contains(text, StringComparison.Ordinal));

    private static void Centred(PdfBuilder pdf, string text, double size, bool bold, double center, double y)
    {
        var font = pdf.Font(bold);
        pdf.Line(text, size, font, center - pdf.Width(text, size, font) / 2, y);
    }

    // ───────────────────────── Stamped number ─────────────────────────

    /// <summary>Adds a field at <paramref name="rect"/> (PDF coordinates) whose appearance is drawn by <paramref name="content"/>.</summary>
    private static void AddField(string path, double[] rect, string content)
    {
        using var document = PdfReader.Open(path, PdfDocumentOpenMode.Modify);
        var font = new PdfDictionary(document);
        font.Elements.SetName("/Type", "/Font");
        font.Elements.SetName("/Subtype", "/Type1");
        font.Elements.SetName("/BaseFont", "/Helvetica");
        font.Elements.SetName("/Encoding", "/WinAnsiEncoding");
        document.Internals.AddObject(font);
        var fonts = new PdfDictionary(document);
        fonts.Elements["/F1"] = font.Reference;
        var resources = new PdfDictionary(document);
        resources.Elements["/Font"] = fonts;
        var appearance = new PdfDictionary(document);
        appearance.Elements.SetName("/Type", "/XObject");
        appearance.Elements.SetName("/Subtype", "/Form");
        appearance.Elements["/BBox"] = new PdfArray(document, new PdfReal(0), new PdfReal(0), new PdfReal(rect[2] - rect[0]), new PdfReal(rect[3] - rect[1]));
        appearance.Elements["/Resources"] = resources;
        appearance.CreateStream(Encoding.ASCII.GetBytes(content));
        document.Internals.AddObject(appearance);
        var states = new PdfDictionary(document);
        states.Elements["/N"] = appearance.Reference;
        var widget = new PdfDictionary(document);
        widget.Elements.SetName("/Type", "/Annot");
        widget.Elements.SetName("/Subtype", "/Widget");
        widget.Elements.SetName("/FT", "/Sig");
        widget.Elements.SetString("/T", "Number");
        widget.Elements.SetInteger("/F", 4 + 128);
        widget.Elements["/Rect"] = new PdfArray(document, [.. rect.Select(v => new PdfReal(v))]);
        widget.Elements["/AP"] = states;
        document.Internals.AddObject(widget);
        if (document.Pages[0].Elements.GetArray("/Annots") is { } fields)
            fields.Elements.Add(widget.Reference!);
        else
            document.Pages[0].Elements["/Annots"] = new PdfArray(document, widget.Reference!);
        document.Save(path);
    }

    [Fact]
    public void Forms_that_draw_each_other_many_times_over_end_the_search()
    {
        var pdf = new PdfBuilder().NewPage();
        pdf.Line("No.:", 12, pdf.Font(), 60, 100);
        var path = Save(pdf);
        AddField(path, [86, 736, 118, 754], "BT /F1 13 Tf 3 4 Td (125) Tj ET");
        using (var document = PdfReader.Open(path, PdfDocumentOpenMode.Modify))
        {
            // Six levels of forty forms, each drawing all of the next level: four billion paths.
            PdfDictionary? next = null;
            for (var level = 0; level < 6; level++)
            {
                var forms = new PdfDictionary(document);
                for (var i = 0; next is not null && i < 40; i++)
                    forms.Elements[$"/X{i}"] = next.Reference;
                var resources = new PdfDictionary(document);
                resources.Elements["/XObject"] = forms;
                next = new PdfDictionary(document);
                next.Elements.SetName("/Subtype", "/Form");
                next.Elements["/Resources"] = resources;
                next.CreateStream("BT (1) Tj ET"u8.ToArray());
                document.Internals.AddObject(next);
            }
            var field = (PdfDictionary)((PdfSharp.Pdf.Advanced.PdfReference)document.Pages[0].Elements.GetArray("/Annots")!.Elements[0]).Value;
            var appearance = (PdfDictionary)((PdfSharp.Pdf.Advanced.PdfReference)field.Elements.GetDictionary("/AP")!.Elements["/N"]!).Value;
            var inner = new PdfDictionary(document);
            inner.Elements["/X"] = next!.Reference;
            appearance.Elements.GetDictionary("/Resources")!.Elements["/XObject"] = inner;
            document.Save(path);
        }

        var watch = System.Diagnostics.Stopwatch.StartNew();
        Assert.Null(Stamped(File.ReadAllBytes(path)));
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(20), $"{watch.Elapsed}");
    }

    /// <summary>What <see cref="PdfStampedText"/> finds on the first page of a PDF; a file PdfPig cannot open has none.</summary>
    internal static PdfStampedText.Stamps? Stamped(byte[] data)
    {
        UglyToad.PdfPig.PdfDocument pdf;
        UglyToad.PdfPig.Content.Page page;
        List<UglyToad.PdfPig.Annotations.Annotation> annotations;
        try
        {
            pdf = UglyToad.PdfPig.PdfDocument.Open(data, new UglyToad.PdfPig.ParsingOptions { UseLenientParsing = true, SkipMissingFonts = true });
            page = pdf.GetPage(1);
            annotations = page.GetAnnotations().ToList();
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return null;
        }
        using (pdf)
            return new PdfStampedText(pdf.Structure.TokenScanner).Read(page, annotations);
    }

    /// <summary>A signed letter's bytes, for the fuzz of <see cref="PdfStampedText"/>.</summary>
    internal static byte[] Sample(string folder)
    {
        var pdf = new PdfBuilder().NewPage();
        pdf.Line("No.:", 12, pdf.Font(), 60, 100);
        var path = pdf.Save(Path.Combine(folder, "stamped.pdf"));
        AddField(path, [86, 736, 118, 754], "BT /F1 13 Tf 0 0 0 rg 3 4 Td (125) Tj ET");
        return File.ReadAllBytes(path);
    }

    private string Numbered(string content)
    {
        var pdf = new PdfBuilder().NewPage();
        pdf.Line("No.:", 12, pdf.Font(), 60, 100);
        pdf.Line("/GM-OFF", 12, pdf.Font(), 120, 100);
        pdf.Paragraph(Text, 12, pdf.Font(), 60, 150, 475, 16);
        var path = Save(pdf);
        // On the blank, a little lower than its line, as signing tools set it.
        AddField(path, [86, 842 - 106, 118, 842 - 88], content);
        return path;
    }

    [Fact]
    public void A_number_stamped_on_a_blank_becomes_text_of_its_line()
    {
        var document = Read(Numbered("BT /F1 13 Tf 0 0 0 rg 3 4 Td (125) Tj ET"));

        Assert.Matches("^No\\.: *125 */GM-OFF$", TextOf(Find(document, "GM-OFF")).Trim());
        Assert.DoesNotContain(All(document).SelectMany(p => p.Inlines), i => i is HImage);
    }

    [Fact]
    public void A_field_that_draws_more_than_text_stays_a_picture()
    {
        var document = Read(Numbered("0.85 0.1 0.1 rg 0 0 32 18 re f BT /F1 13 Tf 0 0 0 rg 3 4 Td (125) Tj ET"));

        Assert.Single(All(document).SelectMany(p => p.Inlines).OfType<HImage>());
        Assert.DoesNotContain(All(document), p => TextOf(p).Contains("125", StringComparison.Ordinal));
    }

    // ───────────────────────── Footnotes, page numbers ─────────────────────────

    [Fact]
    public async Task A_note_at_the_foot_of_the_page_becomes_a_footnote()
    {
        var pdf = new PdfBuilder().NewPage();
        var font = pdf.Font();
        const string Line = "The meeting takes place in room 12";
        pdf.Line(Line, 14, font, 60, 100);
        var end = 60 + pdf.Width(Line, 14, font);
        pdf.Line("1", 9, font, end + 0.5, 95);
        pdf.Line("on Monday.", 14, font, end + 10, 100);
        pdf.Paragraph(Text, 14, font, 60, 130, 475, 18);
        pdf.Line("1", 6.5, font, 60, 756);
        pdf.Line("In the main building, second floor.", 10, font, 66, 760);
        var path = Save(pdf);

        var document = Read(path);

        var place = Find(document, "room 12");
        var note = Assert.Single(place.Inlines.OfType<HNote>());
        Assert.False(note.Endnote);
        Assert.Contains("In the main building", string.Concat(Paragraphs(note.Blocks).Select(TextOf)), StringComparison.Ordinal);
        Assert.DoesNotContain(All(document), p => TextOf(p).Contains("main building", StringComparison.Ordinal));
        using var zip = ZipFile.OpenRead(await ConvertAsync(path));
        Assert.NotNull(zip.GetEntry("word/footnotes.xml"));
    }

    [Fact]
    public void A_link_written_like_a_note_does_no_harm()
    {
        var pdf = new PdfBuilder().NewPage();
        pdf.Line("Read the rules", 12, pdf.Font(), 60, 100);
        pdf.Link("\u0001note:7", 60, 88, 90, 16);
        pdf.Line("Read them again", 12, pdf.Font(), 60, 140);
        pdf.Link("\u0001note:x", 60, 128, 90, 16);

        var document = Read(Save(pdf));

        Assert.Equal(["Read the rules", "Read them again"], All(document).Select(p => TextOf(p).Trim()).Where(t => t.Length > 0));
    }

    /// <summary>Three pages, the second and the third with their number.</summary>
    private string Pages(double numberAt, double firstEndsAt = 300, double secondStartsAt = 80)
    {
        var pdf = new PdfBuilder();
        for (var page = 1; page <= 3; page++)
        {
            pdf.NewPage();
            if (page > 1)
                Centred(pdf, page.ToString(CultureInfo.InvariantCulture), 12, false, 297, numberAt);
            pdf.Paragraph($"Page {page}. {Text}", 12, pdf.Font(), 60, page == 2 ? secondStartsAt : 80, 475, 16);
            if (page == 1)
                pdf.Line("Contact: the office.", 12, pdf.Font(), 60, firstEndsAt);
        }
        return Save(pdf);
    }

    [Fact]
    public async Task Page_numbers_become_an_automatic_number_that_the_first_page_does_not_show()
    {
        var path = Pages(numberAt: 40);

        var document = Read(path);

        var section = Assert.Single(document.Sections);
        var number = Assert.Single(Paragraphs(section.Headers.Single().Blocks));
        Assert.Equal(HFieldKind.PageNumber, Assert.IsType<HField>(Assert.Single(number.Inlines)).Kind);
        Assert.Equal(HAlign.Center, number.Format.Align);
        Assert.True(section.HideFirstHeader);
        Assert.DoesNotContain(All(document), p => TextOf(p).Trim() is "2" or "3");

        // A first footer the document has no use for would take a line of the first page.
        Assert.Empty(Body(await ConvertAsync(path)).Descendants(W + "footerReference"));
    }

    [Fact]
    public void A_first_page_with_text_where_the_others_have_their_number_is_a_section_of_its_own()
    {
        // The number 36 pt above the paper's edge; the last line of the first page just above it.
        var low = Read(Pages(numberAt: 806, firstEndsAt: 792));
        var high = Read(Pages(numberAt: 806));

        Assert.Single(high.Sections);
        Assert.Equal(2, low.Sections.Count);
        Assert.Empty(low.Sections[0].Footers);
        Assert.Single(low.Sections[1].Footers);
        Assert.False(low.Sections[1].HideFirstFooter);
    }

    [Fact]
    public void A_page_that_starts_lower_than_the_others_stays_there()
    {
        var document = Read(Pages(numberAt: 40, secondStartsAt: 120));

        // Word drops the space above the first paragraph of a page: a line as high as the space holds the page break.
        var all = All(document);
        var second = all.FindIndex(p => TextOf(p).StartsWith("Page 2.", StringComparison.Ordinal));
        Assert.True(all[second - 1].PageBreakBefore);
        Assert.False(all[second].PageBreakBefore);
        Assert.InRange(all[second - 1].Format.LineSpacing!.Value.Value, 3800, 4200);
        Assert.True(all[all.FindIndex(p => TextOf(p).StartsWith("Page 3.", StringComparison.Ordinal))].PageBreakBefore);
    }

    // ───────────────────────── Tables ─────────────────────────

    [Fact]
    public void A_table_drawn_in_short_pieces_is_a_table()
    {
        var pdf = new PdfBuilder().NewPage();
        double[] columns = [60, 100, 340, 535], rows = [100, 125, 150, 175];
        const double Thick = 0.48;
        foreach (var y in rows)
        {
            for (var c = 0; c < 3; c++)
                pdf.Bar(columns[c] + Thick, y, columns[c + 1] - columns[c] - Thick, Thick);
        }
        // The sides of a row in two pieces: 3.6 pt at its top, the rest below.
        foreach (var x in columns)
        {
            for (var r = 0; r < 3; r++)
            {
                pdf.Bar(x, rows[r], Thick, 3.6);
                pdf.Bar(x, rows[r] + 3.6, Thick, 25 - 3.6);
            }
        }
        for (var r = 0; r < 3; r++)
        {
            pdf.Line($"{r + 1}", 12, pdf.Font(), 76, rows[r] + 16);
            pdf.Line($"Item {r + 1} of the programme", 12, pdf.Font(), 105, rows[r] + 16);
            pdf.Line($"Unit {r + 1}", 12, pdf.Font(), 345, rows[r] + 16);
        }

        var table = Assert.Single(Read(Save(pdf)).Sections.SelectMany(s => s.Blocks).OfType<HTable>());

        Assert.Equal((3, 3), (table.ColumnCount, table.Rows.Count));
        Assert.Equal(["2", "Item 2 of the programme", "Unit 2"], table.Rows[1].Cells.Select(c => string.Concat(Paragraphs(c.Blocks).Select(TextOf)).Trim()));
        Assert.All(table.Rows.SelectMany(r => r.Cells), c => Assert.Equal(HBorderStyle.Solid, c.Borders!.Value.Left.Style));
    }

    // ───────────────────────── Lines ─────────────────────────

    [Fact]
    public void Titles_of_a_signer_keep_their_lines_and_the_recipients_stay_a_list()
    {
        var pdf = new PdfBuilder().NewPage();
        pdf.Paragraph(Text, 12, pdf.Font(), 60, 100, 475, 16);
        pdf.Line("Recipients:", 11, pdf.Font(bold: true, italic: true), 60, 200);
        // Two items on nearly one centre.
        pdf.Line("- Members of the board;", 10, pdf.Font(), 60, 213);
        pdf.Line("- Heads of all the units;", 10, pdf.Font(), 60, 226);
        pdf.Line("- Archive.", 10, pdf.Font(), 60, 239);
        Centred(pdf, "FOR THE DIRECTOR", 12, true, 420, 200);
        Centred(pdf, "DEPUTY DIRECTOR A", 12, true, 420, 215);
        Centred(pdf, "Nguyen Van A", 12, true, 420, 290);

        var closing = Assert.Single(Read(Save(pdf)).Sections.SelectMany(s => s.Blocks).OfType<HTable>());

        var titles = Paragraphs(closing.Rows[0].Cells[1].Blocks).First(p => TextOf(p).Contains("DIRECTOR", StringComparison.Ordinal));
        Assert.Equal(HAlign.Center, titles.Format.Align);
        Assert.Single(titles.Inlines.OfType<HLineBreak>());
        Assert.All(Paragraphs(closing.Rows[0].Cells[0].Blocks), p => Assert.NotEqual(HAlign.Center, p.Format.Align));
    }

    [Fact]
    public void Labelled_lines_at_one_edge_are_paragraphs_of_their_own()
    {
        var pdf = new PdfBuilder().NewPage();
        var (bold, regular) = (pdf.Font(bold: true), pdf.Font());
        pdf.Line("Time:", 12, bold, 60, 100);
        pdf.Line("at eight in the morning on Monday, the twenty-eighth of December next.", 12, regular, 60 + pdf.Width("Time: ", 12, bold), 100);
        pdf.Line("Place:", 12, bold, 60, 116);
        pdf.Line("hall A of the provincial office.", 12, regular, 60 + pdf.Width("Place: ", 12, bold), 116);
        pdf.Paragraph(Text, 12, regular, 60, 160, 475, 16);

        var document = Read(Save(pdf));

        Assert.NotSame(Find(document, "Time:"), Find(document, "Place:"));
    }

    // ───────────────────────── Justified lines ─────────────────────────

    /// <summary>
    /// Justified paragraphs, set line by line: a line takes one more word when its spaces need not shrink below
    /// <paramref name="least"/> of their width.
    /// </summary>
    private string Justified(double least)
    {
        string[] fonts =
        [
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "arial.ttf"),
            "/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf",
        ];
        var file = fonts.FirstOrDefault(File.Exists);
        Assert.SkipUnless(file is not null, "no font to measure with (Arial, DejaVu Sans) on this system");
        const double Size = 12, Left = 60, Width = 475;
        var pdf = new PdfBuilder().NewPage();
        var font = pdf.TrueType(File.ReadAllBytes(file!));
        var space = pdf.Width("a a", Size, font) - pdf.Width("aa", Size, font);
        double y = 90;
        for (var paragraph = 0; paragraph < 7; paragraph++, y += 8)
        {
            var words = $"{paragraph + 1}00 units. {Text} {Text}".Split(' ');
            for (var start = 0; start < words.Length; y += 18)
            {
                var (count, letters) = (0, 0.0);
                while (start + count < words.Length && letters + pdf.Width(words[start + count], Size, font) + count * least * space <= Width)
                    letters += pdf.Width(words[start + count++], Size, font);
                var gap = start + count == words.Length ? space : (Width - letters) / (count - 1);
                var x = Left;
                foreach (var word in words.Skip(start).Take(count))
                {
                    pdf.Line(word, Size, font, x, y);
                    x += pdf.Width(word, Size, font) + gap;
                }
                start += count;
            }
        }
        return Save(pdf);
    }

    [Theory]
    [InlineData(1, "14")]
    [InlineData(0.75, "15")]
    public async Task The_document_is_laid_out_by_the_word_that_broke_its_lines(double least, string mode)
    {
        var docx = await ConvertAsync(Justified(least));

        using var zip = ZipFile.OpenRead(docx);
        using var settings = new StreamReader(zip.GetEntry("word/settings.xml")!.Open());
        Assert.Contains($"w:name=\"compatibilityMode\" w:uri=\"http://schemas.microsoft.com/office/word\" w:val=\"{mode}\"",
            await settings.ReadToEndAsync(TestContext.Current.CancellationToken), StringComparison.Ordinal);
    }

    // ───────────────────────── Files made to do harm, and rarer layouts ─────────────────────────

    [Fact]
    public async Task An_object_nested_a_hundred_thousand_deep_does_not_end_the_program()
    {
        var path = Numbered("BT /F1 13 Tf 3 4 Td (125) Tj ET");
        var text = Encoding.Latin1.GetString(File.ReadAllBytes(path));
        string Last(string pattern) => System.Text.RegularExpressions.Regex.Matches(text, pattern)[^1].Groups[1].Value;
        var (xref, size, root) = (Last(@"startxref\s+(\d+)"), int.Parse(Last(@"/Size (\d+)"), System.Globalization.CultureInfo.InvariantCulture), Last(@"/Root (\d+ \d+ R)"));
        var deep = $"\n{size} 0 obj\n{new string('[', 100_000)}{new string(']', 100_000)}\nendobj\n";
        text += deep + $"xref\n{size} 1\n{text.Length + 1:0000000000} 00000 n \ntrailer\n<</Size {size + 1}/Root {root}/Prev {xref}>>\nstartxref\n{text.Length + deep.Length}\n%%EOF\n";
        File.WriteAllBytes(path, Encoding.Latin1.GetBytes(text));

        await ConvertAsync(path);

        Assert.Contains("125", TextOf(Find(Read(path), "GM-OFF")), StringComparison.Ordinal);
    }

    [Fact]
    public void An_appearance_that_unpacks_to_megabytes_stays_a_picture()
    {
        var path = Numbered("BT /F1 13 Tf 3 4 Td (125) Tj ET" + new string(' ', 20 << 20));
        using (var document = PdfReader.Open(path, PdfDocumentOpenMode.Modify))
        {
            document.Options.CompressContentStreams = true;
            foreach (var stream in document.Internals.GetAllObjects().OfType<PdfDictionary>().Where(d => d.Stream is not null))
                stream.Stream!.Zip();
            document.Save(path);
        }
        Assert.True(new FileInfo(path).Length < 1 << 20);

        Assert.Null(Stamped(File.ReadAllBytes(path)));
    }

    [Fact]
    public void A_day_written_on_a_seal_stays_part_of_its_picture()
    {
        var path = Numbered("BT /F1 13 Tf 3 4 Td (125) Tj ET");
        AddField(path, [300, 300, 500, 400], "0.9 0.1 0.1 rg 0 0 200 60 re f");
        AddField(path, [310, 330, 490, 350], "BT /F1 12 Tf 2 4 Td (Signed 26/12/2026) Tj ET");

        var document = Read(path);

        Assert.Contains("125", TextOf(Find(document, "GM-OFF")), StringComparison.Ordinal);
        Assert.Contains(All(document).SelectMany(p => p.Inlines), i => i is HImage);
        Assert.DoesNotContain(All(document), p => TextOf(p).Contains("Signed", StringComparison.Ordinal));
    }

    [Fact]
    public void A_day_beside_a_seal_in_the_reach_of_its_field_leaves_the_seal()
    {
        var path = Numbered("BT /F1 13 Tf 3 4 Td (125) Tj ET");
        AddField(path, [300, 300, 500, 400], "0.9 0.1 0.1 rg 0 0 200 60 re f");
        AddField(path, [300, 300, 500, 400], "BT /F1 12 Tf 2 80 Td (Signed 26/12/2026) Tj ET");

        Assert.Contains(All(Read(path)).SelectMany(p => p.Inlines), i => i is HImage);
    }

    /// <summary>A page with a note at its foot, its mark raised at the end of a line.</summary>
    private static void WithNote(PdfBuilder pdf, string mark, string note)
    {
        var font = pdf.Font();
        const string Line = "The meeting takes place in room 12";
        pdf.Line(Line, 14, font, 60, 100);
        var end = 60 + pdf.Width(Line, 14, font);
        pdf.Line(mark, 9, font, end + 0.5, 95);
        pdf.Line("on Monday.", 14, font, end + 14, 100);
        pdf.Paragraph(Text, 14, font, 60, 130, 475, 18);
        pdf.Line(mark, 6.5, font, 60, 756);
        pdf.Line(note, 10, font, 66, 760);
    }

    private static List<string> Notes(HDocument document) =>
        All(document).SelectMany(p => p.Inlines).OfType<HNote>().Select(n => string.Concat(Paragraphs(n.Blocks).Select(TextOf)).Trim()).ToList();

    [Theory]
    [InlineData("1")]
    [InlineData("01")]
    public void A_page_number_in_small_print_under_a_note_is_not_part_of_it(string mark)
    {
        var pdf = new PdfBuilder().NewPage();
        WithNote(pdf, mark, "In the main building.");
        pdf.Line("1", 10, pdf.Font(), 297, 800);
        pdf.NewPage();
        pdf.Paragraph(Text, 14, pdf.Font(), 60, 100, 475, 18);
        pdf.Line("2", 10, pdf.Font(), 297, 800);

        var document = Read(Save(pdf));

        Assert.Equal(["In the main building."], Notes(document));
        Assert.NotEmpty(document.Sections[0].Footers);
    }

    [Fact]
    public void Notes_marked_in_a_header_left_out_are_not_lost()
    {
        var pdf = new PdfBuilder();
        for (var i = 1; i <= 3; i++)
        {
            pdf.NewPage();
            var font = pdf.Font();
            pdf.Line("Annual report", 14, font, 60, 50);
            pdf.Line($"{i}", 9, font, 60.5 + pdf.Width("Annual report", 14, font), 45);
            pdf.Paragraph($"Page {i} " + Text, 14, font, 60, 130, 475, 18);
            pdf.Line($"{i}", 6.5, font, 60, 756);
            pdf.Line($"Real note {i}.", 10, font, 66, 760);
        }

        var document = Read(Save(pdf));

        var all = string.Join('\n', All(document).Select(TextOf).Concat(Notes(document)));
        Assert.All([1, 2, 3], i => Assert.Contains($"Real note {i}.", all, StringComparison.Ordinal));
    }

    [Fact]
    public void A_page_of_thousands_of_short_words_is_read_in_time()
    {
        var pdf = new PdfBuilder().NewPage();
        var font = pdf.Font();
        for (var i = 0; i < 8000; i++)
            pdf.Line("a", 2, font, 20 + i % 200 * 2.8, 30 + i / 200 * 3.5);
        var path = Save(pdf);

        var watch = System.Diagnostics.Stopwatch.StartNew();
        Read(path);
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(20), $"{watch.Elapsed}");
    }
}
