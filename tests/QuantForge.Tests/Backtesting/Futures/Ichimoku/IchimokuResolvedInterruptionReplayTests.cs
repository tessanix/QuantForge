using System.Text.Json;
using System.Security.Cryptography;
using QuantForge.Core.Market;
using QuantForge.Infrastructure.MarketData;
using Xunit;

namespace QuantForge.Tests;

public sealed class IchimokuResolvedInterruptionReplayTests
{
    private static readonly Instrument _es = new("ES", "CME", "USD", 0.25m);
    private static readonly DateTimeOffset _signalAt = new(2024, 1, 8, 16, 30, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset _start = _signalAt.AddMinutes(-78 * 15);
    private static readonly IchimokuReplayOptions _options = new(50000, 50, 4000, 400, 4, 1, 0, TimeZoneInfo.Utc);
    private static readonly Candle _prior = new(_es, _start.AddDays(-1), _start, _start, 100, 110, 90, 100, 1);

    private static IchimokuReplayMinute Frame(
        DateTimeOffset at,
        decimal open,
        decimal high,
        decimal low,
        decimal close
    ) => new(new Candle(_es, at, at.AddMinutes(1), at.AddMinutes(1), open, high, low, close, 1),
        _prior, _signalAt.AddDays(3));

    private static IEnumerable<IchimokuReplayMinute> Warmup()
    {
        yield return Frame(_start.AddDays(-1), 100, 100.25m, 99.75m, 100) with { PriorSession = null };
        for (var at = _start; at < _signalAt; at = at.AddMinutes(1))
            yield return Frame(at, 100, 100.25m, 99.75m, 100) with { ScheduledBreak = at == _start };
    }

    private static FuturesRollSchedule Schedule(DateTimeOffset end) =>
        new([new("ESH4", _start.AddDays(-1), end, _start.AddDays(-1))]);

    [Fact]
    public void FlatMinuteCanProduceDecisionOnlyAtAvailability()
    {
        var rows = Warmup().Append(Frame(_signalAt, 100, 101, 100, 101) with { ResolvedInterruption = true });
        var report = IchimokuReplay.Run(rows, _options, Schedule(_signalAt.AddMinutes(2)), allowResolvedInterruptions: true);
        var interruption = Assert.Single(report.ResolvedInterruptions!);
        Assert.Equal(_signalAt, interruption.BarStartUtc);
        Assert.Equal(_signalAt.AddMinutes(1), interruption.AvailableAtUtc);
        Assert.Equal("ESH4", interruption.ContractId);
        Assert.Equal("DeclaredResolvedFlat", report.ResolvedInterruptionPolicy);
        Assert.Equal(_signalAt.AddMinutes(1), Assert.Single(report.Decisions).AtUtc);
        Assert.NotNull(report.FinalReservation);
        Assert.Empty(report.Events);
        Assert.Empty(report.Trades);
    }

    [Fact]
    public void PendingOrderIsRejectedBeforeTheBarCanFillIt()
    {
        var prefix = Warmup().Append(Frame(_signalAt, 100, 101, 100, 101)).ToArray();
        var before = IchimokuReplay.Run(prefix, _options);
        Assert.NotNull(before.FinalReservation);
        Assert.False(before.HasOpenPosition);
        var at = _signalAt.AddMinutes(1);
        var rows = prefix.Append(Frame(at, 101, 101, 100.5m, 101) with { ResolvedInterruption = true });
        var error = Assert.Throws<InvalidOperationException>(() =>
            IchimokuReplay.Run(rows, _options, Schedule(at.AddMinutes(2)), allowResolvedInterruptions: true));
        Assert.Contains("Engagement actif", error.Message);
        Assert.Contains(at.ToString("O"), error.Message);
    }

    [Fact]
    public void OpenPositionIsRejectedBeforeTheBarCanCloseIt()
    {
        var prefix = Warmup().Append(Frame(_signalAt, 100, 101, 100, 101))
            .Append(Frame(_signalAt.AddMinutes(1), 101, 101, 100.5m, 101)).ToArray();
        Assert.True(IchimokuReplay.Run(prefix, _options).HasOpenPosition);
        var at = _signalAt.AddMinutes(2);
        var rows = prefix.Append(Frame(at, 101, 109, 101, 108.5m) with { ResolvedInterruption = true });
        var error = Assert.Throws<InvalidOperationException>(() =>
            IchimokuReplay.Run(rows, _options, Schedule(at.AddMinutes(2)), allowResolvedInterruptions: true));
        Assert.Contains("Engagement actif", error.Message);
    }

    [Fact]
    public void RefusesInactiveVariantAndUndefinedBoundaries()
    {
        var previous = Frame(_start, 100, 100.25m, 99.75m, 100);
        var at = _start.AddMinutes(1);
        var interrupted = Frame(at, 100, 100.25m, 99.75m, 100) with { ResolvedInterruption = true };
        void Check(IchimokuReplayMinute row) => Assert.Throws<InvalidOperationException>(() =>
            IchimokuReplay.Run([previous, row], _options, Schedule(at.AddMinutes(2)), allowResolvedInterruptions: true));
        Assert.Throws<InvalidOperationException>(() => IchimokuReplay.Run([previous, interrupted], _options, Schedule(at.AddMinutes(2))));
        Assert.Throws<InvalidOperationException>(() => IchimokuReplay.Run([previous, interrupted], _options, allowResolvedInterruptions: true));
        Check(interrupted with { ScheduledBreak = true });
        Check(interrupted with { MissingBarBefore = true });
        Check(interrupted with { LiquidationBarStartUtc = at });
        Check(interrupted with { LiquidationBarStartUtc = at.AddMinutes(1) });
        Check(Frame(at.AddMinutes(1), 100, 100.25m, 99.75m, 100) with { ResolvedInterruption = true });
        var delayed = previous with { Bar = new Candle(_es, _start, at, at.AddTicks(1), 100, 100.25m, 99.75m, 100, 1) };
        Assert.Throws<InvalidOperationException>(() =>
            IchimokuReplay.Run([delayed, interrupted], _options, Schedule(at.AddMinutes(2)), allowResolvedInterruptions: true));
    }

    [Fact]
    public void RefusesContractTransitionOnInterruptedMinute()
    {
        var at = _start.AddMinutes(1);
        var rows = new[] { Frame(_start, 100, 100.25m, 99.75m, 100),
            Frame(at, 100, 100.25m, 99.75m, 100) with { ResolvedInterruption = true } };
        var rolls = new FuturesRollSchedule([new("ESH4", _start, at, _start), new("ESM4", at, at.AddMinutes(2), _start)]);
        var error = Assert.Throws<InvalidOperationException>(() =>
            IchimokuReplay.Run(rows, _options, rolls, allowResolvedInterruptions: true));
        Assert.Contains("changement d'échéance", error.Message);
    }

    [Fact]
    public void DefaultModeOmitsNewPropertiesAndPreservesWitness()
    {
        var rows = Warmup().Append(Frame(_signalAt, 100, 101, 100, 101)).ToArray();
        var implicitDefault = JsonSerializer.Serialize(IchimokuReplay.Run(rows, _options));
        var explicitDefault = JsonSerializer.Serialize(IchimokuReplay.Run(rows, _options, allowResolvedInterruptions: false));
        Assert.Equal(implicitDefault, explicitDefault);
        Assert.DoesNotContain("ResolvedInterruptionPolicy", implicitDefault);
        Assert.DoesNotContain("ResolvedInterruptions", implicitDefault);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void StatusProofIsAnnotatedBeforeReplayAndCannotOverrideEngagement(int state)
    {
        using var sample = new StatusSample(_signalAt.AddMinutes(state));
        var proofs = EsResolvedInterruptionEvidence.Inspect([sample.Session], sample.DirectoryPath, sample.Manifest);
        var proof = Assert.Single(proofs);
        Assert.Equal("ESH4", proof.ContractId);
        var marked = proof.Interruption.MinuteStartUtc;
        var rows = Warmup().Append(Frame(_signalAt, 100, 101, 100, 101));
        if (state >= 1) rows = rows.Append(Frame(_signalAt.AddMinutes(1), 101, 101, 100.5m, 101));
        if (state >= 2) rows = rows.Append(Frame(_signalAt.AddMinutes(2), 101, 109, 101, 108.5m));
        rows = rows.Select(row => row with { LiquidationBarStartUtc = sample.Session.LiquidationBarStartUtc,
            ResolvedInterruption = row.Bar.OpenTimeUtc == marked });
        if (state != 0)
        {
            var error = Assert.Throws<InvalidOperationException>(() =>
                IchimokuReplay.Run(rows, _options, Schedule(sample.Session.CloseUtc), allowResolvedInterruptions: true));
            Assert.Contains("Engagement actif", error.Message);
        }
        else
        {
            var report = IchimokuReplay.Run(rows, _options, Schedule(sample.Session.CloseUtc), allowResolvedInterruptions: true);
            Assert.Equal(marked, Assert.Single(report.ResolvedInterruptions!).BarStartUtc);
            Assert.Equal(marked.AddMinutes(1), Assert.Single(report.Decisions).AtUtc);
            Assert.Empty(report.Events);
        }
    }

    private sealed class StatusSample : IDisposable
    {
        private const string Header = "ts_recv,ts_event,rtype,publisher_id,instrument_id,action,reason,trading_event,is_trading,is_quoting,is_short_sell_restricted,symbol";
        public string DirectoryPath { get; } = Path.Combine(Path.GetTempPath(), "qf-interruption-replay-" + Guid.NewGuid().ToString("N"));
        public EsReplaySession Session { get; } = new(_start, _signalAt.AddMinutes(5), _signalAt.AddMinutes(4));
        public EsStatusEvidenceManifest Manifest { get; }

        public StatusSample(DateTimeOffset minute)
        {
            Directory.CreateDirectory(DirectoryPath);
            string Stamp(DateTimeOffset time, string fraction) => time.ToString("yyyy-MM-dd'T'HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture) + fraction + "Z";
            string Row(
                DateTimeOffset time,
                string action,
                string reason,
                string trading
            ) =>
                $"{Stamp(time, ".000000010")},{Stamp(time, ".000000000")},18,1,17077,{action},{reason},0,{trading},Y,~,ESH4";
            var path = Path.Combine(DirectoryPath, "ESH4.csv");
            File.WriteAllLines(path, [Header, Row(_start, "7", "1", "Y"), Row(minute.AddSeconds(10), "1", "3", "N"),
                Row(minute.AddSeconds(30), "7", "3", "Y"), Row(Session.CloseUtc, "12", "1", "N")]);
            var hash = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))).ToLowerInvariant();
            Manifest = new(EsMissingBarEvidence.SourceName, EsMissingBarEvidence.RequiredCoverageAssumption,
                [new("ESH4", "17077", _start, Session.CloseUtc.AddMinutes(1), hash)]);
        }

        public void Dispose() => Directory.Delete(DirectoryPath, recursive: true);
    }
}
