using PdfSharp.Drawing;
using PdfSharp.Pdf;
using PdfSharp.Pdf.IO;
using TsuFiles.Core.Presets;
using TsuFiles.Engines.Pdf;

namespace TsuFiles.Engines.Tests;

public class PdfPageToolsTests(EngineFixture fx) : IClassFixture<EngineFixture>
{
    private static string MakePdf(string folder, string name, params (double Width, double Height, int Rotation)[] pages)
    {
        var path = Path.Combine(folder, name);
        using var document = new PdfDocument();
        foreach (var (width, height, rotation) in pages)
        {
            var page = document.AddPage();
            page.Width = XUnit.FromPoint(width);
            page.Height = XUnit.FromPoint(height);
            page.Rotate = rotation;
        }
        document.Save(path);
        return path;
    }

    private static string MakeStructuredPdf(string folder, string name)
    {
        var path = Path.Combine(folder, name);
        using var document = new PdfDocument();
        var first = document.AddPage();
        document.AddPage();
        document.Info.Title = "Preserve this title";
        document.Info.Author = "TsuFiles tests";
        document.Outlines.Add("First page", first);
        var field = new PdfDictionary(document);
        field.Elements.SetName("/FT", "/Tx");
        field.Elements.SetString("/T", "Customer");
        field.Elements.SetString("/V", "Alice");
        document.Internals.AddObject(field);
        var fields = new PdfArray(document);
        fields.Elements.Add(field.Reference!);
        var form = new PdfDictionary(document);
        form.Elements.SetString("/TsuFilesFormMarker", "form stays");
        form.Elements["/Fields"] = fields;
        document.Internals.AddObject(form);
        document.Internals.Catalog.Elements["/AcroForm"] = form.Reference;
        var labelStyle = new PdfDictionary(document);
        labelStyle.Elements.SetName("/S", "/D");
        labelStyle.Elements.SetString("/P", "Page ");
        var numbers = new PdfArray(document);
        numbers.Elements.Add(new PdfInteger(0));
        numbers.Elements.Add(labelStyle);
        var labels = new PdfDictionary(document);
        labels.Elements.SetString("/TsuFilesLabelMarker", "labels stay");
        labels.Elements["/Nums"] = numbers;
        document.Internals.AddObject(labels);
        document.Internals.Catalog.Elements["/PageLabels"] = labels.Reference;
        document.Save(path);
        return path;
    }

    private static void AssertStructurePreserved(string path)
    {
        using var result = PdfReader.Open(path, PdfDocumentOpenMode.Import);
        Assert.Equal("Preserve this title", result.Info.Title);
        Assert.Equal("TsuFiles tests", result.Info.Author);
        Assert.Equal("First page", Assert.Single(result.Outlines).Title);
        Assert.Equal("form stays", result.AcroForm.Elements.GetString("/TsuFilesFormMarker"));
        Assert.Equal("Customer", Assert.Single(result.AcroForm.Fields.Names));
        Assert.Equal("labels stay", result.Internals.Catalog.Elements
            .GetDictionary("/PageLabels")!.Elements.GetString("/TsuFilesLabelMarker"));
    }

    [Fact]
    public void Preview_source_keeps_one_cached_snapshot_for_all_pages()
    {
        var folder = fx.NewFolder();
        var source = MakePdf(folder, "preview.pdf", (200, 500, 0), (300, 500, 0));
        var preview = PdfPreviewSource.Open(source);
        File.Delete(source);

        Assert.Equal(2, preview.PageCount);
        Assert.NotEmpty(preview.Preview(0, 100).Png);
        Assert.NotEmpty(preview.Preview(1, 100).Png);
    }

    [Fact]
    public async Task A_pdf_copy_keeps_the_document_structure()
    {
        var folder = fx.NewFolder();
        var job = await fx.ConvertAsync([MakeStructuredPdf(folder, "structured.pdf")], new Preset
        {
            TargetFormat = "pdf",
            Output = { FileNamePattern = "{name}_copy" },
        });

        AssertStructurePreserved(Assert.Single(job.Outputs));
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task A_pdf_copy_accepts_owner_restrictions_and_is_writable(bool ownerOnly, bool readOnly)
    {
        var folder = fx.NewFolder();
        var source = MakeSpecialSource(folder, ownerOnly, readOnly);
        var original = File.ReadAllBytes(source);
        try
        {
            var job = await fx.ConvertAsync([source], new Preset
            {
                TargetFormat = "pdf",
                Output = { FileNamePattern = "{name}_copy" },
            });

            Assert.True(job.State == TsuFiles.Core.Conversion.JobState.Completed,
                string.Join("; ", job.Files.Select(file => file.ErrorDetail)));
            var output = Assert.Single(job.Outputs);
            using var result = PdfReader.Open(output, PdfDocumentOpenMode.Import);
            Assert.Equal([0, 90], result.Pages.Cast<PdfPage>().Select(page => page.Rotate));
            Assert.False(File.GetAttributes(output).HasFlag(FileAttributes.ReadOnly));
            Assert.Equal(original, File.ReadAllBytes(source));
            Assert.Equal(readOnly, File.GetAttributes(source).HasFlag(FileAttributes.ReadOnly));
        }
        finally { File.SetAttributes(source, File.GetAttributes(source) & ~FileAttributes.ReadOnly); }
    }

    private static string MakeSpecialSource(string folder, bool ownerOnly, bool readOnly)
    {
        var source = MakePdf(folder, "source.pdf", (600, 800, 0), (600, 800, 90));
        if (ownerOnly)
        {
            using var document = PdfReader.Open(source, PdfDocumentOpenMode.Modify);
            document.SecuritySettings.OwnerPassword = "owner-only";
            document.SecuritySettings.PermitModifyDocument = false;
            document.Save(source);
        }
        if (readOnly)
            File.SetAttributes(source, File.GetAttributes(source) | FileAttributes.ReadOnly);
        return source;
    }
}
