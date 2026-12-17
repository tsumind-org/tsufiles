// PDF → DOCX in the flowing layout, the default since phiếu TG6, kept as close to the PDF's pages as Word allows: the
// short rules under the motto, the body's name and the title as paragraph borders, rules under words as underlines,
// table rows as high as in the PDF (Word adds the cells' margins and the rule to a row's height), empty cells as small
// as the table's text, "- " items of Vietnamese documents ending where the next paragraph starts at the dash, centred
// lines with blanks left for a number kept as one centred line, and two centred lines of a heading cell centred.

using TsuFiles.Core.Conversion;
using TsuFiles.Core.Presets;
using TsuFiles.Engines.Hwp.Hwpx;
using TsuFiles.Engines.Pdf;
using static TsuFiles.Engines.Tests.DocxAssert;

namespace TsuFiles.Engines.Tests;

public class PdfFlowingFitTests(EngineFixture fx) : IClassFixture<EngineFixture>
{
    private async Task<string> ConvertAsync(string input)
    {
        // The default preset: flowing.
        var job = await fx.ConvertAsync([input], new Preset { TargetFormat = "docx", Pdf = { AutoOcr = false } });
        Assert.True(job.State == JobState.Completed, string.Join("; ", job.Files.Select(f => $"{f.ErrorKey} {f.ErrorDetail}")));
        return job.Outputs.Single();
    }

    private HDocument Read(string path) => PdfDocumentReader.ReadLayout(path, Path.Combine(fx.NewFolder(), "media"));

    private static void Centred(PdfBuilder pdf, string text, double size, bool bold, double center, double y)
    {
        var font = pdf.Font(bold);
        pdf.Line(text, size, font, center - pdf.Width(text, size, font) / 2, y);
    }

    /// <summary>The heading of an administrative document with its three short rules, and a line of body text.</summary>
    private static string Heading(string folder)
    {
        var pdf = new PdfBuilder().NewPage();
        Centred(pdf, "PROVINCE", 12, false, 150, 60);
        Centred(pdf, "DEPARTMENT OF INFORMATION", 12, true, 150, 75);
        pdf.Rule(120, 80, 180, 80, 0.8);
        Centred(pdf, "SOCIALIST REPUBLIC OF VIET NAM", 12, true, 400, 60);
        Centred(pdf, "Independence - Freedom", 12, true, 400, 75);
        pdf.Rule(320, 80, 480, 80, 0.8); // wider than the line, as Word users draw it
        Centred(pdf, "DECISION", 14, true, 297, 130);
        Centred(pdf, "On the training course", 13, true, 297, 147);
        pdf.Rule(260, 152, 334, 152, 0.8);
        pdf.Line("The office asks every unit to register its officers for the course.", 12, pdf.Font(), 60, 190);
        return pdf.Save(Path.Combine(folder, "heading.pdf"));
    }

    [Fact]
    public async Task Short_rules_under_a_line_become_paragraph_borders_as_wide_as_the_rule()
    {
        var path = Heading(fx.NewFolder());

        var document = Read(path);
        var all = Paragraphs(document.Sections.SelectMany(s => s.Blocks)).ToList();
        var rules = all.Where(p => p.Format.Borders is { Bottom.Style: HBorderStyle.Solid }).ToList();
        Assert.Equal(3, rules.Count);
        Assert.All(rules, r => Assert.Empty(r.Inlines));
        Assert.All(rules, r => Assert.Equal(HLineSpacingKind.Fixed, r.Format.LineSpacing!.Value.Kind));
        // The title's rule runs from 260 to 334 pt; the text area from 54 pt (the body's name) to 505 pt (the motto's rule
        // side): the paragraph is indented to the rule's ends.
        var title = rules[^1];
        Assert.InRange((title.Format.Left ?? 0) / 100.0, 203, 208);
        Assert.InRange((title.Format.Right ?? 0) / 100.0, 165, 176);
        Assert.DoesNotContain(all.SelectMany(p => p.Inlines).OfType<HText>(), t => t.Format.Underline == true);

        var body = Body(await ConvertAsync(path));
        var borders = body.Descendants(W + "pBdr").ToList();
        Assert.Equal(3, borders.Count);
        Assert.All(borders, b => Assert.NotNull(b.Element(W + "bottom")));
    }

    [Fact]
    public void A_rule_from_the_first_word_to_the_last_underlines_them()
    {
        var folder = fx.NewFolder();
        var pdf = new PdfBuilder().NewPage();
        var font = pdf.Font();
        pdf.Line("Read the", 12, font, 60, 100);
        var start = 60 + pdf.Width("Read the ", 12, font);
        pdf.Line("training guide", 12, font, start, 100);
        pdf.Line("first.", 12, font, start + pdf.Width("training guide ", 12, font), 100);
        pdf.Rule(start, 102, start + pdf.Width("training guide", 12, font), 102, 0.6);
        var path = pdf.Save(Path.Combine(folder, "underline.pdf"));

        var paragraphs = Paragraphs(Read(path).Sections.SelectMany(s => s.Blocks)).ToList();

        var underlined = paragraphs.SelectMany(p => p.Inlines).OfType<HText>().Where(t => t.Format.Underline == true).Select(t => t.Text.Trim());
        Assert.Equal("training guide", string.Join(" ", underlined).Replace("  ", " ", StringComparison.Ordinal).Trim());
        Assert.DoesNotContain(paragraphs, p => p.Format.Borders is not null);
    }

    /// <summary>A ruled table of 7 pt figures in rows 14 pt high, half its cells empty.</summary>
    private static string Figures(string folder)
    {
        var pdf = new PdfBuilder().NewPage();
        double[] xs = [60, 160, 220, 280];
        double[] ys = [100, 114, 128, 142];
        foreach (var y in ys)
            pdf.Rule(xs[0], y, xs[^1], y);
        foreach (var x in xs)
            pdf.Rule(x, ys[0], x, ys[^1]);
        var font = pdf.Font();
        for (var r = 0; r < 3; r++)
        {
            pdf.Line($"Row {r + 1}", 7, font, 63, ys[r] + 10);
            pdf.Line($"{(r + 1) * 12}", 7, font, 163, ys[r] + 10);
        }
        return pdf.Save(Path.Combine(folder, "figures.pdf"));
    }

    [Fact]
    public void Rows_keep_the_height_of_the_PDF_in_Word_and_empty_cells_the_size_of_the_text()
    {
        var path = Figures(fx.NewFolder());

        var table = Read(path).Sections.SelectMany(s => s.Blocks).OfType<HTable>().Single();

        // 14 pt in the PDF: Word adds the cells' top and bottom margins and the rule above (0.5 pt).
        var margins = (table.CellMargin!.Value.Top + table.CellMargin.Value.Bottom) / 100.0;
        Assert.All(table.Rows, row => Assert.InRange(row.Height!.Value / 100.0 + margins + 0.5, 13.5, 14.5));
        var empty = table.Rows.SelectMany(r => r.Cells).Where(c => Paragraphs(c.Blocks).All(p => TextOf(p).Length == 0)).ToList();
        Assert.Equal(3, empty.Count);
        Assert.All(empty, c => Assert.Equal(700, ((HParagraph)c.Blocks.Single()).MarkFormat.Size));
    }

    [Fact]
    public void A_line_starting_at_the_dash_of_the_item_above_starts_a_paragraph()
    {
        var folder = fx.NewFolder();
        var pdf = new PdfBuilder().NewPage();
        var font = pdf.Font();
        pdf.Paragraph("Some text before the list sets where the lines of the page start on the left margin.", 12, font, 60, 80, 470, 16);
        pdf.Line("- Working hours: from 7 to 17 on the same day.", 12, font, 96, 130);
        pdf.Line("The office asks all officers to follow this notice.", 12, font, 96, 146);
        var path = pdf.Save(Path.Combine(folder, "dash.pdf"));

        var texts = Paragraphs(Read(path).Sections.SelectMany(s => s.Blocks)).Select(TextOf).Where(t => t.Length > 0).ToList();

        Assert.Contains(texts, t => t.StartsWith("- Working hours", StringComparison.Ordinal) && t.EndsWith("same day.", StringComparison.Ordinal));
        Assert.Contains(texts, t => t.StartsWith("The office asks", StringComparison.Ordinal));
    }

    [Fact]
    public void A_centred_line_with_blanks_for_the_number_stays_one_centred_line()
    {
        var folder = fx.NewFolder();
        var pdf = new PdfBuilder().NewPage();
        var italic = pdf.Font(italic: true);
        pdf.Paragraph("The body of the page, a long line of text from the left margin to the right one, sets the text area.", 12, pdf.Font(), 60, 60, 475, 16);
        var (first, second) = ("(Attached to letter No.", "/OFF-IT of month 11 year 2026)");
        var width = pdf.Width(first, 12, italic) + 90 + pdf.Width(second, 12, italic);
        var left = (60 + 535) / 2.0 - width / 2;
        pdf.Line(first, 12, italic, left, 120);
        pdf.Line(second, 12, italic, left + width - pdf.Width(second, 12, italic), 120);
        var path = pdf.Save(Path.Combine(folder, "blank.pdf"));

        var paragraph = Paragraphs(Read(path).Sections.SelectMany(s => s.Blocks)).Single(p => TextOf(p).Contains("Attached", StringComparison.Ordinal));

        Assert.Equal(HAlign.Center, paragraph.Format.Align);
        Assert.Null(paragraph.Format.Tabs);
        Assert.Contains("No.  ", TextOf(paragraph), StringComparison.Ordinal);
        Assert.Contains("/OFF-IT", TextOf(paragraph), StringComparison.Ordinal);
    }

    [Fact]
    public void The_motto_and_the_line_under_it_are_centred_in_their_cell()
    {
        var folder = fx.NewFolder();
        var pdf = new PdfBuilder().NewPage();
        Centred(pdf, "PROVINCE", 12, false, 150, 60);
        Centred(pdf, "DEPARTMENT", 12, true, 150, 75);
        // Two paragraphs of one line each, sharing a centre: neither is wider than the other by accident.
        Centred(pdf, "SOCIALIST REPUBLIC OF VIET NAM", 12, true, 400, 60);
        Centred(pdf, "Independence - Freedom - Happiness", 13, true, 400, 78);
        var path = pdf.Save(Path.Combine(folder, "motto.pdf"));

        var table = Read(path).Sections.SelectMany(s => s.Blocks).OfType<HTable>().First();
        var right = Paragraphs(table.Rows.SelectMany(r => r.Cells).Where(c => c.Column == 1).SelectMany(c => c.Blocks))
            .Where(p => TextOf(p).Length > 0).ToList();

        Assert.Contains(right, p => TextOf(p).StartsWith("SOCIALIST", StringComparison.Ordinal));
        Assert.All(right, p => Assert.Equal(HAlign.Center, p.Format.Align));
    }

    [Fact]
    public void Paragraphs_ending_together_are_justified_although_a_wider_line_sets_the_text_area()
    {
        var folder = fx.NewFolder();
        var pdf = new PdfBuilder().NewPage();
        var font = pdf.Font();
        // Lines of equal width end together at the justified edge; the date line below goes 40 points past it.
        const string Full = "The office asks every unit to register its officers";
        for (var p = 0; p < 3; p++)
        {
            var y = 100 + p * 60;
            pdf.Line(Full, 12, font, 60, y);
            pdf.Line(p == 0 ? "for the course." : p == 1 ? "in time." : "this month.", 12, font, 60, y + 15);
        }
        pdf.Line("Done at the office of the committee on the twenty fourth of November", 12, font, 60, 300);
        var path = pdf.Save(Path.Combine(folder, "justified.pdf"));

        var paragraphs = Paragraphs(Read(path).Sections.SelectMany(s => s.Blocks)).Where(p => TextOf(p).Contains("office asks", StringComparison.Ordinal)).ToList();

        Assert.Equal(3, paragraphs.Count);
        Assert.All(paragraphs, p => Assert.Equal(HAlign.Justify, p.Format.Align));
    }

    [Fact]
    public void Lines_set_tighter_than_the_font_keep_their_distance_exactly()
    {
        // 14.5 pt text 16 pt apart (Word's single spacing would be 16.7): "at least" would stretch every line.
        var pdf = new PdfBuilder().NewPage();
        var font = pdf.Font();
        for (var n = 0; n < 4; n++)
            pdf.Line("The office asks every unit to register its officers " + n, 14.5, font, 60, 100 + n * 16);
        var path = pdf.Save(Path.Combine(fx.NewFolder(), "tight.pdf"));

        var paragraph = Paragraphs(Read(path).Sections.SelectMany(s => s.Blocks)).Single(p => TextOf(p).Contains("office asks", StringComparison.Ordinal));

        Assert.Equal(HLineSpacingKind.Fixed, paragraph.Format.LineSpacing!.Value.Kind);
    }

    [Fact]
    public void The_second_line_of_two_headings_stays_in_the_table_though_together_it_is_in_the_middle_of_the_page()
    {
        // The geometry of a real decision: "XÃ NÚI CẤM" and "Độc lập - Tự do" share a baseline and their common middle is
        // the middle of the page, like one centred line with a blank in it.
        var pdf = new PdfBuilder().NewPage();
        Centred(pdf, "PEOPLE'S COMMITTEE", 13, true, 159, 70);
        Centred(pdf, "SOCIALIST REPUBLIC OF VIET NAM", 13, true, 400, 70);
        Centred(pdf, "NUI CAM", 13, true, 159, 86);
        Centred(pdf, "Independence - Freedom", 13, true, 400, 86);
        pdf.Line("The chairman decides to establish the editorial board of the portal of the commune", 12, pdf.Font(), 85, 160);
        pdf.Line("and its members are named below.", 12, pdf.Font(), 85, 176);
        var path = pdf.Save(Path.Combine(fx.NewFolder(), "stacked.pdf"));

        var table = Assert.Single(Read(path).Sections.SelectMany(s => s.Blocks).OfType<HTable>());
        string Column(int column) => string.Join("|", Paragraphs(table.Rows.SelectMany(r => r.Cells).Where(c => c.Column == column).SelectMany(c => c.Blocks)).Select(TextOf));

        Assert.Contains("NUI CAM", Column(0), StringComparison.Ordinal);
        Assert.Contains("Independence", Column(1), StringComparison.Ordinal);
    }

    [Fact]
    public void A_page_starting_right_of_the_shared_margin_is_indented_to_its_place()
    {
        // Page 2 has a list hanging 15 points out to the left: the margin of all pages follows it.
        var pdf = new PdfBuilder().NewPage();
        pdf.Line("The office asks every unit to register its officers for the course", 12, pdf.Font(), 85, 100);
        pdf.Line("before the end of the month.", 12, pdf.Font(), 85, 116);
        pdf.NewPage();
        pdf.Line("- File: office of the council.", 12, pdf.Font(), 70, 100);
        var path = pdf.Save(Path.Combine(fx.NewFolder(), "shifted.pdf"));

        var document = Read(path);
        var paragraphs = Paragraphs(document.Sections.SelectMany(s => s.Blocks)).ToList();
        double LeftOf(string text) => (document.Sections[0].Page!.Left + (paragraphs.Single(p => TextOf(p).Contains(text, StringComparison.Ordinal)).Format.Left ?? 0)) / 100.0;

        Assert.Equal(85, LeftOf("office asks"), 1.0);
        Assert.Equal(70, LeftOf("File:"), 1.0);
    }

    [Fact]
    public void The_list_of_recipients_between_the_closing_bands_joins_them_in_one_table()
    {
        // The closing block of a real letter: "Recipients:" beside the signer's title, the list going on under it while the
        // right column leaves room for the signature, its last line ("- File: …") beside the signer's name.
        var pdf = new PdfBuilder().NewPage();
        var (regular, bold) = (pdf.Font(), pdf.Font(true));
        pdf.Line("The office asks every unit to register its officers for the course.", 13, regular, 85, 440);
        pdf.Line("Recipients:", 12, bold, 85, 500);
        Centred(pdf, "ON BEHALF OF THE COMMITTEE", 13, true, 420, 500);
        Centred(pdf, "CHAIRMAN", 13, true, 420, 516);
        string[] list = ["- As above;", "- The schools of the commune;", "- The council of the commune;", "- The office of the committee;"];
        for (var n = 0; n < list.Length; n++)
            pdf.Line(list[n], 11, regular, 85, 514 + n * 13);
        pdf.Line("- File: VT.", 11, regular, 85, 590);
        Centred(pdf, "Nguyen Van An", 13, true, 420, 590);
        var path = pdf.Save(Path.Combine(fx.NewFolder(), "closing.pdf"));

        var table = Assert.Single(Read(path).Sections.SelectMany(s => s.Blocks).OfType<HTable>());
        string Column(int column) => string.Join("|", Paragraphs(table.Rows.SelectMany(r => r.Cells).Where(c => c.Column == column).SelectMany(c => c.Blocks))
            .Select(TextOf).Where(t => t.Length > 0));

        var left = Column(0);
        Assert.True(left.IndexOf("Recipients:", StringComparison.Ordinal) < left.IndexOf("schools", StringComparison.Ordinal)
            && left.IndexOf("schools", StringComparison.Ordinal) < left.IndexOf("File: VT.", StringComparison.Ordinal), left);
        Assert.Contains("Nguyen Van An", Column(1), StringComparison.Ordinal);
    }

    [Fact]
    public void A_single_line_set_further_above_than_the_page_pitch_is_a_paragraph_of_its_own()
    {
        // "Kính gửi: …" 22.5 points above the first "Căn cứ …" line, the body 16 points apart: no line of one paragraph.
        var pdf = new PdfBuilder().NewPage();
        var font = pdf.Font();
        pdf.Line("To: the department of science and technology.", 14, font, 174, 200);
        pdf.Line("Under the law on the state budget;", 14, font, 107, 222.5);
        for (var n = 0; n < 4; n++)
            pdf.Line((n == 0 ? "Under the decree of the government on the safety of" : "the information systems of the offices of the commune") + " " + n, 14, font, n == 0 ? 107 : 80, 245 + n * 16);
        var path = pdf.Save(Path.Combine(fx.NewFolder(), "spaced.pdf"));

        var paragraphs = Paragraphs(Read(path).Sections.SelectMany(s => s.Blocks)).Select(TextOf).Where(t => t.Length > 0).ToList();

        Assert.Contains(paragraphs, p => p.StartsWith("To:", StringComparison.Ordinal) && !p.Contains("budget", StringComparison.Ordinal));
        Assert.Contains(paragraphs, p => p.StartsWith("Under the decree", StringComparison.Ordinal) && p.Contains("systems", StringComparison.Ordinal));
    }

    [Fact]
    public void Justified_text_keeps_its_width_when_another_page_reaches_further_right()
    {
        // The margin of all pages follows the long line of page 2; the justified text of page 1 must not grow into it.
        const string Full = "The office asks every unit of the commune to register all of its officers for the";
        var pdf = new PdfBuilder().NewPage();
        var font = pdf.Font();
        for (var p = 0; p < 3; p++)
        {
            pdf.Line(Full, 12, font, 60, 100 + p * 60);
            pdf.Line("course.", 12, font, 60, 115 + p * 60);
        }
        pdf.NewPage();
        const string Wide = Full + " one";
        pdf.Line(Wide, 12, font, 60, 100);
        var beyond = pdf.Width(Wide, 12, font) - pdf.Width(Full, 12, font);
        Assert.InRange(beyond, 5, 36);
        var path = pdf.Save(Path.Combine(fx.NewFolder(), "narrower.pdf"));

        var paragraphs = Paragraphs(Read(path).Sections.SelectMany(s => s.Blocks)).Where(p => TextOf(p).Contains("course.", StringComparison.Ordinal)).ToList();

        Assert.Equal(3, paragraphs.Count);
        Assert.All(paragraphs, p => Assert.Equal(beyond, (p.Format.Right ?? 0) / 100.0, 1.0));
    }
}
