using System.IO.Compression;
using System.Text;
using PdfSharp.Pdf;
using PdfSharp.Pdf.IO;
using TsuFiles.Core.Presets;
using TsuFiles.Engines.Pdf;

namespace TsuFiles.Engines.Tests;

/// <summary>
/// Phase PS1: small made-up PDFs on which PDFsharp overflows the stack. Without <see cref="PdfSharpGuard"/> these tests
/// don't fail, they end the test process.
/// </summary>
public class PdfSharpGuardTests
{
    private const int Deep = 100_000;
    private const string Catalog = "<< /Type /Catalog /Pages 2 0 R >>";
    private const string Pages = "<< /Type /Pages /Kids [3 0 R] /Count 1 >>";
    private const string Page = "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 595 842] >>";

    private static string Repeat(string text, int count) => new StringBuilder(text.Length * count).Insert(0, text, count).ToString();
    private static string Arrays(int depth) => Repeat("[", depth) + Repeat("]", depth);
    private static string Dictionaries(int depth) => Repeat("<</A", depth) + " 0" + Repeat(">>", depth);

    /// <summary>A PDF with a classic xref table of the objects 1, 2, 3...</summary>
    private static byte[] Classic(string trailer, params string[] objects)
    {
        var text = new StringBuilder("%PDF-1.4\n");
        var offsets = new List<int>();
        for (var i = 0; i < objects.Length; i++)
        {
            offsets.Add(text.Length);
            text.Append(i + 1).Append(" 0 obj\n").Append(objects[i]).Append("\nendobj\n");
        }
        var xref = text.Length;
        text.Append($"xref\n0 {objects.Length + 1}\n0000000000 65535 f\r\n");
        foreach (var offset in offsets)
            text.Append($"{offset:D10} 00000 n\r\n");
        text.Append($"trailer\n<< /Size {objects.Length + 1} /Root 1 0 R {trailer} >>\nstartxref\n{xref}\n%%EOF\n");
        return Encoding.Latin1.GetBytes(text.ToString());
    }

    /// <summary>A PDF whose objects 1, 2, 3... all sit in one object stream, found through a cross-reference stream.</summary>
    private static byte[] Compressed(bool deflate, params string[] objects)
    {
        var header = new StringBuilder();
        var body = new StringBuilder();
        for (var i = 0; i < objects.Length; i++)
        {
            header.Append(i + 1).Append(' ').Append(body.Length).Append(' ');
            body.Append(objects[i]).Append('\n');
        }
        var (holder, table) = (objects.Length + 1, objects.Length + 2);
        var data = Encoding.Latin1.GetBytes(header.ToString() + body);
        if (deflate)
        {
            using var packed = new MemoryStream();
            using (var zlib = new ZLibStream(packed, CompressionLevel.Fastest, leaveOpen: true))
                zlib.Write(data);
            data = packed.ToArray();
        }

        using var pdf = new MemoryStream();
        void Write(string text) => pdf.Write(Encoding.Latin1.GetBytes(text));
        Write("%PDF-1.5\n");
        var holderAt = (int)pdf.Position;
        Write($"{holder} 0 obj\n<< /Type /ObjStm /N {objects.Length} /First {header.Length} /Length {data.Length}{(deflate ? " /Filter /FlateDecode" : "")} >>\nstream\n");
        pdf.Write(data);
        Write("\nendstream\nendobj\n");
        var tableAt = (int)pdf.Position;
        var entries = new List<byte> { 0, 0, 0, 0, 0, 0 };
        void Entry(byte type, int field, byte last) =>
            entries.AddRange([type, (byte)(field >> 24), (byte)(field >> 16), (byte)(field >> 8), (byte)field, last]);
        for (var i = 0; i < objects.Length; i++)
            Entry(2, holder, (byte)i);
        Entry(1, holderAt, 0);
        Entry(1, tableAt, 0);
        Write($"{table} 0 obj\n<< /Type /XRef /Size {table + 1} /Root 1 0 R /W [1 4 1] /Length {entries.Count} >>\nstream\n");
        pdf.Write(entries.ToArray());
        Write($"\nendstream\nendobj\nstartxref\n{tableAt}\n%%EOF\n");
        return pdf.ToArray();
    }

    /// <summary>Object stream 5 holds object 10, which is the /Length of object stream 6.</summary>
    private static byte[] LengthInObjectStream(string length)
    {
        using var pdf = new MemoryStream();
        void Write(string text) => pdf.Write(Encoding.Latin1.GetBytes(text));
        var at = new Dictionary<int, int>();
        void Add(int number, string body)
        {
            at[number] = (int)pdf.Position;
            Write($"{number} 0 obj\n{body}\nendobj\n");
        }
        Write("%PDF-1.5\n");
        Add(1, Catalog);
        Add(2, Pages);
        Add(3, Page);
        Add(5, $"<< /Type /ObjStm /N 1 /First 5 /Length {length.Length + 5} >>\nstream\n10 0 {length}\nendstream");
        Add(6, "<< /Type /ObjStm /N 1 /First 5 /Length 10 0 R >>\nstream\n11 0 7\nendstream");
        var table = (int)pdf.Position;
        at[7] = table;
        Write("7 0 obj\n<< /Type /XRef /Size 12 /Root 1 0 R /W [1 4 1] /Length 72 >>\nstream\n");
        for (var number = 0; number < 12; number++)
        {
            var (type, field) = number is 10 or 11 ? (2, number - 5) : at.TryGetValue(number, out var offset) ? (1, offset) : (0, 0);
            pdf.Write([(byte)type, (byte)(field >> 24), (byte)(field >> 16), (byte)(field >> 8), (byte)field, 0]);
        }
        Write($"\nendstream\nendobj\nstartxref\n{table}\n%%EOF\n");
        return pdf.ToArray();
    }

    /// <summary>Three sections; PDFsharp ends up with the catalog of the middle trailer (object 4), not the newest one's.</summary>
    private static byte[] OlderRoot(string pages)
    {
        var text = new StringBuilder("%PDF-1.4\n");
        var at = new List<int> { 0 };
        foreach (var body in new[] { Catalog, Pages, Page, "<< /Type /Catalog /Pages 5 0 R >>", pages })
        {
            at.Add(text.Length);
            text.Append($"{at.Count - 1} 0 obj\n{body}\nendobj\n");
        }
        int Section(int first, int count, string trailer)
        {
            var start = text.Length;
            text.Append($"xref\n{first} {count}\n");
            for (var i = first; i < first + count; i++)
                text.Append($"{at[i]:D10} 00000 n\r\n");
            text.Append($"trailer\n<< /Size 6 {trailer} >>\n");
            return start;
        }
        var oldest = Section(4, 2, "/Root 4 0 R");
        var middle = Section(3, 1, $"/Root 4 0 R /Prev {oldest}");
        var newest = Section(1, 2, $"/Root 1 0 R /Prev {middle}");
        return Encoding.Latin1.GetBytes(text.Append($"startxref\n{newest}\n%%EOF\n").ToString());
    }

    private static byte[] SelfPrevious()
    {
        var at = Encoding.Latin1.GetString(Classic("", Catalog, Pages, Page)).IndexOf("xref\n0 ", StringComparison.Ordinal);
        return Classic($"/Prev {at}", Catalog, Pages, Page);
    }

    /// <summary>Runs on a stack as small as that of a Windows thread-pool thread (Linux gives 8 MB, which hides an overflow).</summary>
    private static void OnSmallStack(Action work)
    {
        Exception? error = null;
        var thread = new Thread(() => error = Record.Exception(work), 1536 * 1024);
        thread.Start();
        thread.Join();
        if (error is not null)
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Throw(error);
    }

    /// <summary>
    /// Chains of streams whose /Length is the next one: too short for the meter, but PDFsharp throws again at every
    /// level when the chain ends in an error, and that alone overflows a small stack.
    /// </summary>
    [Theory]
    [InlineData(2)]
    [InlineData(50)]
    [InlineData(100)]
    [InlineData(200)]
    [InlineData(300)]
    [InlineData(400)]
    [InlineData(1_000)]
    public void A_chain_of_stream_lengths_fails_with_an_exception(int links)
    {
        var pdf = Classic("", [Catalog, Pages, Page,
            .. Enumerable.Range(5, links).Select(next => $"<< /Length {next} 0 R >>\nstream\nx\nendstream"), "/NotANumber"]);
        OnSmallStack(() =>
        {
            foreach (var mode in new[] { PdfDocumentOpenMode.Import, PdfDocumentOpenMode.Modify })
                Assert.NotNull(Record.Exception(() => PdfSharpGuard.Open(pdf, mode, TestContext.Current.CancellationToken)));
        });
    }

    [Fact]
    public void Unusual_but_sound_files_are_opened()
    {
        var ct = TestContext.Current.CancellationToken;
        using var length = PdfSharpGuard.Open(LengthInObjectStream("6"), PdfDocumentOpenMode.Import, ct);
        Assert.Equal(1, length.PageCount);
        using var older = PdfSharpGuard.Open(OlderRoot("<< /Type /Pages /Kids [3 0 R 3 0 R] /Count 2 >>"), PdfDocumentOpenMode.Import, ct);
        Assert.Equal(2, older.PageCount);
        using var indirect = PdfSharpGuard.Open(Classic("", Catalog, Pages, Page, "<< /Length 5 0 R >>\nstream\nx\nendstream", "1"), PdfDocumentOpenMode.Modify, ct);
        Assert.Equal(1, indirect.PageCount);
    }

    public static TheoryData<string> Traps =>
    [
        "arrays", "dictionaries", "bracket hidden in a string", "trailer", "compressed arrays", "compressed dictionaries",
        "object stream without a filter", "stream lengths", "page tree loop", "deep page tree", "page tree that doubles",
        "stream length in another object stream", "page tree of an older trailer", "trailer that is its own predecessor",
    ];

    private static byte[] Trap(string name) => name switch
    {
        "arrays" => Classic("", Catalog, Pages, Page, Arrays(Deep)),
        "dictionaries" => Classic("", Catalog, Pages, Page, Dictionaries(Deep)),
        "bracket hidden in a string" => Classic("", Catalog, Pages, Page, Repeat("[(])%]\n", Deep)),
        "trailer" => Classic("/X " + Arrays(Deep), Catalog, Pages, Page),
        "compressed arrays" => Compressed(true, Catalog, Pages, Page, Arrays(Deep)),
        "compressed dictionaries" => Compressed(true, Catalog, Pages, Page, Dictionaries(Deep)),
        "object stream without a filter" => Compressed(false, Catalog, Pages, Page, Repeat("[(])", Deep)),
        "stream lengths" => Classic("", [Catalog, Pages, Page,
            .. Enumerable.Range(5, Deep / 5).Select(next => $"<< /Length {next} 0 R >>\nstream\nx\nendstream"), "1"]),
        "page tree loop" => Classic("", Catalog, "<< /Type /Pages /Kids [2 0 R] /Count 1 >>"),
        "deep page tree" => Classic("", [Catalog,
            .. Enumerable.Range(3, Deep / 5).Select(next => $"<< /Type /Pages /Kids [{next} 0 R] /Count 1 >>"), Page]),
        "page tree that doubles" => Classic("", [Catalog,
            .. Enumerable.Range(3, 60).Select(next => $"<< /Type /Pages /Kids [{next} 0 R {next} 0 R] /Count 2 >>"), Page]),
        "stream length in another object stream" => LengthInObjectStream(Arrays(Deep)),
        "page tree of an older trailer" => OlderRoot("<< /Type /Pages /Kids [5 0 R] /Count 1 >>"),
        "trailer that is its own predecessor" => SelfPrevious(),
        _ => throw new ArgumentOutOfRangeException(nameof(name)),
    };

    private static string TempPdf() => Path.Combine(Path.GetTempPath(), $"tsufiles-test-{Guid.NewGuid():N}.pdf");

    [Theory]
    [MemberData(nameof(Traps))]
    public async Task Every_way_to_open_a_pdf_refuses_the_trap(string name)
    {
        var ct = TestContext.Current.CancellationToken;
        var pdf = Trap(name);
        var (input, output) = (TempPdf(), TempPdf());
        try
        {
            await File.WriteAllBytesAsync(input, pdf, ct);
            Assert.Throws<PdfTooDeepException>(() => PdfSharpConverter.Open(input, PdfDocumentOpenMode.Import, ct));
            Assert.Throws<PdfTooDeepException>(() => PdfSharpConverter.OpenForChanges(input, ct));
            Assert.Throws<PdfTooDeepException>(() => PdfSheets.Write(input, output, new PdfOptions { PagesPerSheet = 2 }, null, ct));
            Assert.Throws<PdfTooDeepException>(() => PdfBlankPages.Remove(input));
            Assert.Null(PdfHiddenText.Create(pdf));
            await Assert.ThrowsAsync<PdfTooDeepException>(() => new PdfSharpConverter().MergeAsync([input, input], output, ct));
        }
        finally
        {
            File.Delete(input);
            File.Delete(output);
        }
    }

    /// <summary>Around the limits: whatever the guard lets through must then be opened, copied and saved without a crash.</summary>
    [Theory]
    [InlineData(PdfSharpGuard.MaxDepth, true)]
    [InlineData(PdfSharpGuard.MaxDepth + 1, false)]
    [InlineData(600, false)]
    [InlineData(1_000, false)]
    [InlineData(2_000, false)]
    [InlineData(5_000, false)]
    public void Objects_may_nest_as_deep_as_the_limit(int depth, bool allowed) => OnSmallStack(() =>
    {
        foreach (var value in new[] { Arrays(depth), Dictionaries(depth) })
        {
            // The page refers to it, so that it is copied with the page.
            var page = Page.Replace("/MediaBox", "/Deep 4 0 R /MediaBox", StringComparison.Ordinal);
            foreach (var pdf in new[] { Classic("", Catalog, Pages, page, value), Compressed(true, Catalog, Pages, page, value) })
            {
                if (!allowed)
                {
                    Assert.Throws<PdfTooDeepException>(() => PdfSharpGuard.Open(pdf, PdfDocumentOpenMode.Import, TestContext.Current.CancellationToken));
                    continue;
                }
                using var source = PdfSharpGuard.Open(pdf, PdfDocumentOpenMode.Import, TestContext.Current.CancellationToken);
                using var copy = new PdfDocument();
                copy.AddPage(source.Pages[0]);
                using var saved = new MemoryStream();
                copy.Save(saved, closeStream: false);
                using var changed = PdfSharpGuard.Open(pdf, PdfDocumentOpenMode.Modify, TestContext.Current.CancellationToken);
                Assert.Equal(1, changed.PageCount);
                Assert.True(saved.Length > depth);
            }
        }
    });

    [Theory]
    [InlineData(10, false)]
    [InlineData(5_000, true)]
    public void A_pdf_only_its_owner_may_change_is_checked_too(int depth, bool refused)
    {
        var path = TempPdf();
        try
        {
            var writer = new Thread(() =>
            {
                using var document = new PdfDocument();
                document.AddPage();
                var array = new PdfArray(document);
                document.Internals.AddObject(array);
                for (var i = 1; i < depth; i++)
                {
                    var inner = new PdfArray(document);
                    array.Elements.Add(inner);
                    array = inner;
                }
                document.Pages[0].Elements["/Deep"] = document.Internals.GetAllObjects().OfType<PdfArray>().First(a => a.Elements.Count == 1 && a.Elements[0] is PdfArray).Reference;
                document.SecuritySettings.OwnerPassword = "test-owner-not-real";
                document.Save(path);
            }, 256 * 1024 * 1024);
            writer.Start();
            writer.Join();

            var ct = TestContext.Current.CancellationToken;
            if (refused)
            {
                Assert.Throws<PdfTooDeepException>(() => PdfSharpConverter.Open(path, PdfDocumentOpenMode.Import, ct));
                return;
            }
            using var opened = PdfSharpConverter.OpenForChanges(path, ct);
            Assert.Equal(1, opened.PageCount);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void A_wide_page_tree_and_a_page_listed_twice_are_fine()
    {
        const int count = 3_000;
        var kids = string.Join(' ', Enumerable.Range(3, count).Select(i => $"{i} 0 R"));
        var many = Classic("", [Catalog, $"<< /Type /Pages /Kids [{kids}] /Count {count} >>", .. Enumerable.Repeat(Page, count)]);
        using var opened = PdfSharpGuard.Open(many, PdfDocumentOpenMode.Import, TestContext.Current.CancellationToken);
        Assert.Equal(count, opened.PageCount);

        var twice = Classic("", Catalog, "<< /Type /Pages /Kids [3 0 R 3 0 R] /Count 2 >>", Page);
        using var both = PdfSharpGuard.Open(twice, PdfDocumentOpenMode.Import, TestContext.Current.CancellationToken);
        Assert.Equal(2, both.PageCount);
    }

    [Fact]
    public void A_file_that_is_no_pdf_fails_with_PDFsharps_own_error()
    {
        var error = Record.Exception(() => PdfSharpGuard.Open("not a pdf"u8.ToArray(), PdfDocumentOpenMode.Import, TestContext.Current.CancellationToken));
        Assert.NotNull(error);
        Assert.IsNotType<PdfTooDeepException>(error);
        Assert.IsNotType<TypeInitializationException>(error);
    }

    [Fact]
    public void Cancelling_stops_the_look_at_the_file()
    {
        using var cancelled = new CancellationTokenSource();
        cancelled.Cancel();
        Assert.ThrowsAny<OperationCanceledException>(() => PdfSharpGuard.Open(Classic("", Catalog, Pages, Page), PdfDocumentOpenMode.Import, cancelled.Token));
    }

    /// <summary>PDFsharp may only be given a file through the guard; the one exception reads a page Tesseract has just written.</summary>
    [Fact]
    public void No_code_opens_a_pdf_around_the_guard()
    {
        var root = AppContext.BaseDirectory;
        while (!File.Exists(Path.Combine(root, "TsuFiles.slnx")))
            root = Path.GetDirectoryName(root) ?? throw new DirectoryNotFoundException("TsuFiles.slnx");
        var around = Directory.EnumerateFiles(Path.Combine(root, "src"), "*.cs", SearchOption.AllDirectories)
            .Where(f => File.ReadLines(f).Any(l => l.Contains("PdfReader.Open(", StringComparison.Ordinal)
                && !l.TrimStart().StartsWith("//", StringComparison.Ordinal)))
            .Select(f => Path.GetFileName(f)!)
            .Order(StringComparer.Ordinal);
        Assert.Equal(["PdfSharpGuard.cs", "TesseractConverter.cs"], around);
    }
}
