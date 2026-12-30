// The progress shown while an engine that reports none runs (ProgressEstimate), and the LibreOffice profiles prepared
// before the first conversion.

using TsuFiles.Engines.Infrastructure;
using TsuFiles.Engines.Office;

namespace TsuFiles.Engines.Tests;

public class ProgressEstimateTests(EngineFixture fx) : IClassFixture<EngineFixture>
{
    [Fact]
    public void Progress_estimate_rises_towards_the_bound_and_never_reaches_it()
    {
        var values = new[] { 0, 0.5, 1, 2, 4, 8, 30 }.Select(t => ProgressEstimate.Value(t, typical: 2, from: 0.1, to: 0.9)).ToList();

        Assert.Equal(0.1, values[0], 6);
        Assert.True(values.Zip(values.Skip(1)).All(p => p.Second > p.First));
        Assert.True(values[^1] < 0.9);
        Assert.InRange(ProgressEstimate.Value(2, typical: 2, from: 0.1, to: 0.9), 0.6, 0.62); // 1 - 1/e of the way
    }

    [Fact]
    public async Task Progress_estimate_reports_while_running_and_stops_when_disposed()
    {
        var reports = new List<double>();
        var sink = new SyncProgress(v => { lock (reports) reports.Add(v); });
        int Count()
        {
            lock (reports)
                return reports.Count;
        }

        using (ProgressEstimate.Start(sink, TimeSpan.FromSeconds(1)))
        {
            // Timer callbacks run late on a busy machine (CI runners): wait for two reports, up to 10 s.
            var deadline = DateTime.UtcNow.AddSeconds(10);
            while (Count() < 2 && DateTime.UtcNow < deadline)
                await Task.Delay(50, TestContext.Current.CancellationToken);
        }
        // A callback that was already running when the estimate was disposed may still report once.
        await Task.Delay(100, TestContext.Current.CancellationToken);
        var count = Count();
        await Task.Delay(400, TestContext.Current.CancellationToken);

        Assert.True(count >= 2, $"only {count} reports");
        Assert.Equal(count, Count());
        lock (reports)
            Assert.All(reports, v => Assert.InRange(v, 0.1, 0.9));
    }

    [Fact]
    public async Task LibreOffice_warm_up_prepares_every_profile_once()
    {
        var env = new EngineEnvironment(Path.Combine(fx.NewFolder(), "data"));
        var libreOffice = new LibreOfficeConverter(env);
        Assert.SkipUnless(libreOffice.GetStatus().IsAvailable, "LibreOffice not found");

        Assert.Equal(2, await libreOffice.WarmUpAsync(TestContext.Current.CancellationToken));
        Assert.All(Directory.GetDirectories(Path.Combine(env.DataDirectory, "libreoffice-profiles")),
            profile => Assert.True(Directory.Exists(Path.Combine(profile, "user"))));
        Assert.Equal(0, await libreOffice.WarmUpAsync(TestContext.Current.CancellationToken));
    }

    /// <summary>IProgress that reports synchronously (Progress&lt;T&gt; posts to the thread pool).</summary>
    private sealed class SyncProgress(Action<double> report) : IProgress<double>
    {
        public void Report(double value) => report(value);
    }
}
