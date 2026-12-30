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

    /// <summary>A page of text, a page with nothing or with <paramref name="faint"/> print, and a page of text with <paramref name="number"/>.</summary>
    private string WithBlankPage(string? number = null, bool faint = false)
    {
        var pdf = new PdfBuilder().NewPage();
        pdf.Paragraph($"Page one. {Text}", 12, pdf.Font(), 60, 80, 475, 16);
        pdf.NewPage();
        if (faint)
        {
            using var bitmap = new SkiaSharp.SKBitmap(300, 40);
            bitmap.Erase(new SkiaSharp.SKColor(240, 240, 240));
            var file = Path.Combine(fx.NewFolder(), "faint.png");
            using (var data = bitmap.Encode(SkiaSharp.SKEncodedImageFormat.Png, 100))
                File.WriteAllBytes(file, data.ToArray());
            pdf.Picture(file, 100, 300, 300, 40);
        }
        pdf.NewPage();
        if (number is not null)
            Centred(pdf, number, 12, false, 297, 40);
        pdf.Paragraph($"Page three. {Text}", 12, pdf.Font(), 60, 80, 475, 16);
        return Save(pdf);
    }

    [Fact]
    public void A_page_with_nothing_on_it_is_left_out()
    {
        var document = Read(WithBlankPage());

        // It was a white picture as large as the page (TG8d).
        Assert.Empty(All(document).SelectMany(p => p.Inlines).OfType<HImage>());
        Assert.Single(All(document), p => p.PageBreakBefore);
        Assert.StartsWith("Page three.", TextOf(All(document).Single(p => p.PageBreakBefore)), StringComparison.Ordinal);
    }

    [Fact]
    public void A_page_with_only_faint_print_stays()
    {
        var document = Read(WithBlankPage(faint: true));

        Assert.Single(All(document).SelectMany(p => p.Inlines).OfType<HImage>());
    }

    [Theory]
    [InlineData("2", true)]
    [InlineData("3", false)] // Word would show 2 there.
    public void The_automatic_number_counts_the_pages_without_the_blank_one(string number, bool automatic)
    {
        var document = Read(WithBlankPage(number));

        Assert.Equal(automatic ? 1 : 0, document.Sections.Sum(s => s.Headers.Count));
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

    // ───────────────────────── Turned pages, big arrays, odd matrices ─────────────────────────

    private static PdfDictionary Behind(PdfItem? item) => (PdfDictionary)((PdfSharp.Pdf.Advanced.PdfReference)item!).Value;

    private static PdfArray Reals(PdfSharp.Pdf.PdfDocument document, params double[] values) => new(document, [.. values.Select(v => new PdfReal(v))]);

    [Theory]
    [InlineData(0, 20)]
    [InlineData(90, 0)]
    [InlineData(90, 20)]
    [InlineData(270, 0)]
    [InlineData(270, 20)]
    public void A_number_stamped_on_a_page_shown_turned_becomes_text_of_its_line(int rotate, double inset)
    {
        var path = Numbered("BT /F1 13 Tf 0 0 0 rg 3 4 Td (125) Tj ET");
        PdfBuilder.Turn(path, rotate, inset: inset);
        using (var document = PdfReader.Open(path, PdfDocumentOpenMode.Modify))
        {
            TurnField(document, Behind(document.Pages[0].Elements.GetArray("/Annots")!.Elements[0]), rotate);
            document.Save(path);
        }

        var read = Read(path);

        Assert.Matches("^No\\.: *125 */GM-OFF$", TextOf(Find(read, "GM-OFF")).Trim());
        Assert.DoesNotContain(All(read).SelectMany(p => p.Inlines), i => i is HImage);
    }

    /// <summary>Turns an annotation of a page as <see cref="PdfBuilder.Turn"/> turns the page's content.</summary>
    private static void TurnField(PdfSharp.Pdf.PdfDocument document, PdfDictionary field, int rotate)
    {
        if (rotate == 0)
            return;
        var rect = field.Elements.GetArray("/Rect")!;
        double At(int i) => rect.Elements.GetReal(i);
        field.Elements["/Rect"] = rotate == 90
            ? Reals(document, 842 - At(3), At(0), 842 - At(1), At(2))
            : Reals(document, At(1), 595 - At(2), At(3), 595 - At(0));
        if (field.Elements.GetDictionary("/AP") is { } states)
            Behind(states.Elements["/N"]).Elements["/Matrix"] = rotate == 90 ? Reals(document, 0, 1, -1, 0, 0, 0) : Reals(document, 0, -1, 1, 0, 0, 0);
    }

    /// <summary>Written by hand: PDFsharp puts the boxes a page inherits into the page itself.</summary>
    [Theory]
    [InlineData("/MediaBox[0 0 595 842]", "")]
    [InlineData("/MediaBox[0 0 595 842]/CropBox[20 20 575 822]", "")]
    [InlineData("/CropBox[50 60 575 822]", "/MediaBox[0 0 595 842]")]
    [InlineData("", "/MediaBox[0 0 595 842]/CropBox[20 20 575 822]")]
    [InlineData("/MediaBox[0 0 100 100]", "/MediaBox[0 0 595 842]/CropBox[20 20 575 822]")]
    public void A_stamped_number_stays_on_its_line_whichever_way_the_page_has_its_boxes(string above, string own)
    {
        static string Stream(string entries, string content) => $"<<{entries}/Length {content.Length}>>\nstream\n{content}\nendstream";
        string[] objects =
        [
            "<</Type/Catalog/Pages 2 0 R>>",
            $"<</Type/Pages/Count 1/Kids[3 0 R]{above}>>",
            $"<</Type/Page/Parent 2 0 R{own}/Resources<</Font<</F1 5 0 R>>>>/Contents 4 0 R/Annots[6 0 R]>>",
            Stream("", "BT /F1 12 Tf 60 742 Td (No.:) Tj 60 0 Td (/GM-OFF) Tj -60 -40 Td (The office asks every unit to review the list.) Tj ET"),
            "<</Type/Font/Subtype/Type1/BaseFont/Helvetica/Encoding/WinAnsiEncoding>>",
            "<</Type/Annot/Subtype/Widget/FT/Sig/F 132/Rect[86 736 118 754]/AP<</N 7 0 R>>>>",
            Stream("/Type/XObject/Subtype/Form/BBox[0 0 32 18]/Resources<</Font<</F1 5 0 R>>>>", "BT /F1 13 Tf 3 4 Td (125) Tj ET"),
        ];
        var pdf = new StringBuilder("%PDF-1.7\n");
        var places = new List<int>();
        for (var i = 0; i < objects.Length; i++)
        {
            places.Add(pdf.Length);
            pdf.Append(CultureInfo.InvariantCulture, $"{i + 1} 0 obj\n{objects[i]}\nendobj\n");
        }
        var start = pdf.Length;
        pdf.Append(CultureInfo.InvariantCulture, $"xref\n0 {objects.Length + 1}\n0000000000 65535 f \n");
        foreach (var place in places)
            pdf.Append(CultureInfo.InvariantCulture, $"{place:0000000000} 00000 n \n");
        pdf.Append(CultureInfo.InvariantCulture, $"trailer\n<</Size {objects.Length + 1}/Root 1 0 R>>\nstartxref\n{start}\n%%EOF\n");
        var path = Path.Combine(fx.NewFolder(), "boxes.pdf");
        File.WriteAllText(path, pdf.ToString(), Encoding.Latin1);

        Assert.Matches("^No\\.: *125 */GM-OFF$", TextOf(Find(Read(path), "GM-OFF")).Trim());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(90)]
    [InlineData(270)]
    public void Seals_and_links_of_a_page_shown_turned_are_kept(int rotate)
    {
        var pdf = new PdfBuilder().NewPage();
        pdf.Paragraph(Text, 12, pdf.Font(), 60, 100, 475, 16);
        pdf.Line("Rules", 12, pdf.Font(), 60, 200);
        var path = Save(pdf);
        AddField(path, [300, 400, 400, 460], "0.85 0.1 0.1 rg 0 0 100 60 re f");
        PdfBuilder.Turn(path, rotate);
        using (var document = PdfReader.Open(path, PdfDocumentOpenMode.Modify))
        {
            var annotations = document.Pages[0].Elements.GetArray("/Annots")!;
            TurnField(document, Behind(annotations.Elements[0]), rotate);
            var action = new PdfDictionary(document);
            action.Elements.SetName("/S", "/URI");
            action.Elements.SetString("/URI", "https://example.com/rules");
            var link = new PdfDictionary(document);
            link.Elements.SetName("/Type", "/Annot");
            link.Elements.SetName("/Subtype", "/Link");
            link.Elements["/Rect"] = Reals(document, 58, 842 - 204, 100, 842 - 186);
            link.Elements["/A"] = action;
            document.Internals.AddObject(link);
            TurnField(document, link, rotate);
            annotations.Elements.Add(link.Reference!);
            document.Save(path);
        }

        var inlines = All(Read(path)).SelectMany(p => p.Inlines).ToList();

        var seal = Assert.Single(inlines.OfType<HImage>());
        Assert.InRange(seal.Width!.Value, 9900, 10100);
        Assert.InRange(seal.Height!.Value, 5900, 6100);
        Assert.Equal("https://example.com/rules", Assert.Single(inlines.OfType<HLink>()).Target);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(90)]
    [InlineData(270)]
    public void A_picture_lying_on_its_side_is_kept_as_the_page_shows_it(int rotate)
    {
        var folder = fx.NewFolder();
        var pdf = new PdfBuilder().NewPage();
        pdf.Paragraph(Text, 12, pdf.Font(), 60, 100, 475, 16);
        pdf.Picture(PdfBuilder.Photo(folder, "photo.jpg", ImageMagick.MagickFormat.Jpeg), 100, 200, 200, 120);
        var path = Save(pdf);
        if (rotate != 0)
        {
            using var document = PdfReader.Open(path, PdfDocumentOpenMode.Modify);
            // The picture's matrix, turned about the middle of its place.
            var stream = document.Pages[0].Contents.Elements.GetDictionary(0)!.Stream!;
            var content = Encoding.Latin1.GetString(stream.UnfilteredValue);
            var turned = System.Text.RegularExpressions.Regex.Replace(content, @"200(\.0+)? 0 0 120(\.0+)? \S+ \S+ cm",
                rotate == 90 ? "0 200 -120 0 260 482 cm" : "0 -200 120 0 140 682 cm");
            Assert.NotEqual(content, turned);
            stream.Value = Encoding.Latin1.GetBytes(turned);
            document.Pages[0].Contents.Elements.GetDictionary(0)!.Elements.Remove("/Filter");
            document.Save(path);
        }

        var picture = Assert.Single(All(Read(path)).SelectMany(p => p.Inlines).OfType<HImage>());

        Assert.Equal(rotate != 0, picture.Height > picture.Width);
        var file = new ImageMagick.MagickImageInfo(picture.Path);
        Assert.Equal(rotate != 0, file.Height > file.Width);
    }

    [Fact]
    public void A_big_array_used_by_the_fields_of_many_pages_is_copied_within_a_limit()
    {
        const int Pages = 4;
        var pdf = new PdfBuilder();
        for (var i = 0; i < Pages; i++)
            pdf.NewPage().Line("No.:", 12, pdf.Font(), 60, 100);
        var path = Save(pdf);
        AddField(path, [86, 736, 118, 754], "BT /F1 13 Tf 3 4 Td (125) Tj ET");
        using (var document = PdfReader.Open(path, PdfDocumentOpenMode.Modify))
        {
            var field = document.Pages[0].Elements.GetArray("/Annots")!.Elements[0];
            var big = new PdfArray(document, [.. Enumerable.Repeat(1, 500_000).Select(v => new PdfInteger(v))]);
            document.Internals.AddObject(big);
            Behind(Behind(field).Elements.GetDictionary("/AP")!.Elements["/N"]).Elements["/Big"] = big.Reference;
            for (var i = 1; i < Pages; i++)
                document.Pages[i].Elements["/Annots"] = new PdfArray(document, field);
            document.Save(path);
        }

        using var opened = UglyToad.PdfPig.PdfDocument.Open(path);
        var stamps = new PdfStampedText(opened.Structure.TokenScanner);
        var read = opened.GetPages().Select(p => stamps.Read(p, p.GetAnnotations().ToList()) is not null).ToList();

        // Half a million numbers a page: the second page goes over a million tokens, and its field stays a picture.
        Assert.Equal([true, false, false, false], read);
    }

    [Theory]
    [InlineData(1e300)]
    [InlineData(1e12)]
    [InlineData(1e6)]
    public void Words_set_unthinkably_far_apart_do_not_use_up_the_memory(double far)
    {
        var pdf = new PdfBuilder().NewPage();
        pdf.Paragraph(Text, 12, pdf.Font(), 60, 100, 475, 16);
        var path = Save(pdf);
        using (var document = PdfReader.Open(path, PdfDocumentOpenMode.Modify))
        {
            // The page's text once more, where the matrix puts it.
            var contents = document.Pages[0].Contents;
            var text = contents.Elements.GetDictionary(0)!.Stream!.UnfilteredValue;
            var matrix = string.Create(CultureInfo.InvariantCulture, $"\nq 1 0 0 1 {far:F0} 0 cm\n");
            contents.AppendContent().CreateStream([.. Encoding.ASCII.GetBytes(matrix), .. text, .. "\nQ\n"u8]);
            document.Save(path);
        }

        var before = GC.GetAllocatedBytesForCurrentThread();
        Assert.Contains("officers", HDocumentWalker.AllText(Read(path)), StringComparison.Ordinal);
        Assert.InRange(GC.GetAllocatedBytesForCurrentThread() - before, 0, 200L << 20);
    }

    [Fact]
    public void A_page_of_forty_thousand_words_is_read_in_time()
    {
        var pdf = new PdfBuilder().NewPage();
        var font = pdf.Font();
        for (var i = 0; i < 40_000; i++)
            pdf.Line("a", 1, font, 20 + i % 400 * 1.4, 20 + i / 400 * 8);
        var path = Save(pdf);

        var watch = System.Diagnostics.Stopwatch.StartNew();
        Read(path);
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(30), $"{watch.Elapsed}");
    }
}
