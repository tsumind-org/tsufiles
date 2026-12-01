// The Microsoft Office engine (Windows, where Office is installed): what it offers and that it wins over LibreOffice
// and the built-in route for Office files. Converting needs Office itself, measured by hand against Word and Excel
// (phiếu TG1); these tests pretend which Office programs are installed.

using TsuFiles.Core.Conversion;
using TsuFiles.Engines.Office;

namespace TsuFiles.Engines.Tests;

public class MicrosoftOfficeConverterTests(EngineFixture fx) : IClassFixture<EngineFixture>
{
    [Fact]
    public void Office_files_go_to_pdf_and_old_formats_to_new_ones_only_on_windows_with_office()
    {
        var all = new MicrosoftOfficeConverter(_ => true);
        var wordOnly = new MicrosoftOfficeConverter(progId => progId == "Word.Application");
        var none = new MicrosoftOfficeConverter(_ => false);

        Assert.Empty(none.Edges);
        Assert.False(none.GetStatus().IsAvailable);
        if (!OperatingSystem.IsWindows())
        {
            Assert.Empty(all.Edges);
            Assert.Equal("engine.reason.unsupported_platform", all.GetStatus().ReasonKey);
            return;
        }

        Assert.True(all.GetStatus().IsAvailable);
        foreach (var (from, to) in new[] { ("docx", "pdf"), ("doc", "docx"), ("rtf", "pdf"), ("xlsx", "pdf"), ("xls", "xlsx"), ("pptx", "pdf"), ("ppt", "pptx") })
            Assert.Contains(all.Edges, e => e.From == from && e.To == to && e.Cost == 0);
        Assert.DoesNotContain(all.Edges, e => e.From == e.To);
        Assert.DoesNotContain(all.Edges, e => e.From == "pdf");
        Assert.All(wordOnly.Edges, e => Assert.Contains(e.From, new[] { "docx", "doc", "docm", "dotx", "dot", "rtf", "odt" }));
        Assert.Equal("Word → PDF", wordOnly.GetStatus().Detail);
    }

    [Fact]
    public void Office_wins_over_libreoffice_and_the_built_in_route_where_it_is_installed()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Microsoft Office runs on Windows only.");
        var office = new MicrosoftOfficeConverter(_ => true);
        // Every engine at the bottom of the list (the most a priority adds), LibreOffice included as if installed. Office
        // keeps its place in EngineRegistry (before LibreOffice), which settles a tie such as PPTX → PDF, where
        // LibreOffice is preferred for slides (cost 0 too).
        var planner = new RoutePlanner(fx.Converters.Select(c => c.Id == office.Id ? office : c), _ => 9);

        foreach (var (from, to) in new[] { ("docx", "pdf"), ("xlsx", "pdf"), ("pptx", "pdf"), ("doc", "docx") })
            Assert.Equal("msoffice", Assert.Single(planner.Plan(from, to)!.Steps).Converter.Id);
    }

    [Fact]
    public void A_busy_office_is_retried_as_long_as_the_conversion_may_take_and_a_refusal_is_not()
    {
        const int rejected = 1, retryLater = 2;
        // Excel busy (starting, recalculating, laying out pages): retry, as RPC_E_CALL_REJECTED failed 2 of 10 workbooks.
        Assert.Equal(OfficeMessageFilter.RetryAfterMilliseconds, OfficeMessageFilter.RetryDelay(retryLater, 0));
        // A workbook of 20,000 rows kept Excel busy for more than a minute.
        Assert.Equal(OfficeMessageFilter.RetryAfterMilliseconds, OfficeMessageFilter.RetryDelay(retryLater, 90_000));
        // Not past the conversion's timeout: the call fails then, and the conversion goes on through the next best route.
        Assert.Equal(MicrosoftOfficeConverter.Timeout, OfficeMessageFilter.MaxWait);
        Assert.Equal(-1, OfficeMessageFilter.RetryDelay(retryLater, (int)OfficeMessageFilter.MaxWait.TotalMilliseconds));
        // The tick count wraps after 24.8 days of uptime: never retry for ever on a bogus elapsed time.
        Assert.Equal(-1, OfficeMessageFilter.RetryDelay(retryLater, -5));
        // A server that refuses outright will not change its mind.
        Assert.Equal(-1, OfficeMessageFilter.RetryDelay(rejected, 0));
    }

    [Fact]
    [System.Runtime.Versioning.SupportedOSPlatform("windows")]
    public void The_message_filter_needs_an_sta_thread_and_puts_the_previous_one_back()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "COM message filters are a Windows thing.");
        Exception? error = null;
        var thread = new Thread(() =>
        {
            try
            {
                using (OfficeMessageFilter.Register())
                {
                }
                // Registering again after disposing works: the first one was taken off the thread.
                using (OfficeMessageFilter.Register())
                {
                }
            }
            catch (Exception ex)
            {
                error = ex;
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        Assert.Null(error);

        var mta = new Thread(() => error = Record.Exception(() => OfficeMessageFilter.Register().Dispose()));
        mta.SetApartmentState(ApartmentState.MTA);
        mta.Start();
        mta.Join();
        Assert.IsType<InvalidOperationException>(error);
    }
}
