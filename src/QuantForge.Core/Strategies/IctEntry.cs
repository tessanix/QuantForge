using QuantForge.Core.Market;

namespace QuantForge.Core.Strategies;

public enum IctEntrySide { Long, Short }

/// <summary>Seuils exploratoires, prix en points ES et ratios sans unité.</summary>
public sealed record IctEntryParameters(
    decimal MinimumAtrPoints = 0.5m,
    decimal WickDistanceAtr = 2m,
    decimal OppositeWickAtr = 3m,
    decimal SmallRewardRatio = 1m,
    decimal LargeRewardRatio = 3m
);

/// <summary>
/// Les agrégats et indicateurs sont construits par l'appelant. Le calendrier appelant
/// atteste la continuité et la bonne séance/semaines précédentes ainsi que les roulements.
/// </summary>
public sealed record IctEntryInputs(
    Candle CurrentM5,
    Candle PartialH4,
    Candle PreviousDay,
    Candle? EarlierDay,
    Candle PreviousWeek,
    Candle SinceMidnight,
    decimal AtrPoints,
    DateTimeOffset AtrAvailableAtUtc,
    IctSwingTrendResult SwingTrend,
    DateTimeOffset SwingTrendAvailableAtUtc,
    bool PositionOpen,
    bool WindowAlreadyUsed
);

/// <summary>Distances théoriques en points depuis la clôture M5 ; aucun prix d'exécution n'est promis.</summary>
public sealed record IctEntrySignal(IctEntrySide Side, decimal RiskPoints, decimal TargetPoints, decimal RewardRatio);

public sealed record IctEntryDecision(IctEntrySignal? Signal, string? Refusal);

public static class IctEntry
{
    private static readonly TimeZoneInfo _newYork = TimeZoneInfo.FindSystemTimeZoneById("America/New_York");

    public static IctEntryDecision Evaluate(
        IctEntryInputs input,
        IctEntryParameters parameters,
        DateTimeOffset decisionTime
    ) {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(parameters);
        var current = input.CurrentM5 ?? throw new ArgumentException("Bougie M5 absente.");
        var h4 = input.PartialH4 ?? throw new ArgumentException("Bougie H4 partielle absente.");
        var day = input.PreviousDay ?? throw new ArgumentException("Séance précédente absente.");
        var week = input.PreviousWeek ?? throw new ArgumentException("Semaine précédente absente.");
        var today = input.SinceMidnight ?? throw new ArgumentException("Agrégat depuis minuit absent.");
        var trend = input.SwingTrend ?? throw new ArgumentException("Tendance absente.");
        if (parameters.MinimumAtrPoints < 0 || parameters.WickDistanceAtr <= 0 ||
            parameters.OppositeWickAtr <= 0 || parameters.SmallRewardRatio <= 0 ||
            parameters.LargeRewardRatio <= parameters.SmallRewardRatio)
            throw new ArgumentException("Paramètres ICT invalides.");
        static bool OffTick(Candle candle) => new[] { candle.Open, candle.High, candle.Low, candle.Close }
            .Any(price => price % 0.25m != 0);
        if (current.Instrument.Symbol != "ES" || current.Instrument.TickSize != 0.25m ||
            current.CloseTimeUtc != current.OpenTimeUtc.AddMinutes(5) ||
            current.OpenTimeUtc.Minute % 5 != 0 || current.OpenTimeUtc.Second != 0 ||
            current.OpenTimeUtc.Ticks % TimeSpan.TicksPerMinute != 0 ||
            h4.Instrument != current.Instrument || day.Instrument != current.Instrument ||
            week.Instrument != current.Instrument || today.Instrument != current.Instrument ||
            day.CloseTimeUtc > current.OpenTimeUtc || week.CloseTimeUtc > current.OpenTimeUtc ||
            h4.CloseTimeUtc != current.CloseTimeUtc || today.CloseTimeUtc != current.CloseTimeUtc ||
            input.AtrAvailableAtUtc < current.AvailableAtUtc || input.SwingTrendAvailableAtUtc < current.AvailableAtUtc)
            throw new ArgumentException("Agrégats, disponibilité ou instrument ICT incompatibles.");
        if (!current.IsAvailableAt(decisionTime) || !h4.IsAvailableAt(decisionTime) ||
            !day.IsAvailableAt(decisionTime) || !week.IsAvailableAt(decisionTime) ||
            !today.IsAvailableAt(decisionTime) || input.AtrAvailableAtUtc > decisionTime ||
            input.SwingTrendAvailableAtUtc > decisionTime)
            return new(null, "DataUnavailable");
        if (input.AtrPoints < 0 || h4.Close != current.Close || today.Close != current.Close ||
            h4.High < current.High || h4.Low > current.Low || today.High < current.High || today.Low > current.Low ||
            new[] { current, h4, day, week, today }.Any(OffTick))
            throw new ArgumentException("Prix, ATR ou agrégats ICT incompatibles.");

        var local = TimeZoneInfo.ConvertTime(current.OpenTimeUtc, _newYork).DateTime;
        var sessionAnchor = local.Date.AddHours(18);
        if (local < sessionAnchor) sessionAnchor = sessionAnchor.AddDays(-1);
        var elapsed = (int)(local - sessionAnchor).TotalMinutes;
        var h4Local = sessionAnchor.AddMinutes(elapsed / 240 * 240);
        var midnightLocal = local.Date;
        if (_newYork.IsInvalidTime(h4Local) || _newYork.IsAmbiguousTime(h4Local) ||
            _newYork.IsInvalidTime(midnightLocal) || _newYork.IsAmbiguousTime(midnightLocal))
            return new(null, "AmbiguousCalendar");
        var h4Start = new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(h4Local, _newYork));
        var midnightStart = new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(midnightLocal, _newYork));
        if (h4.OpenTimeUtc != h4Start || today.OpenTimeUtc != midnightStart)
            throw new ArgumentException("Début H4 ou minuit New York incompatible.");
        if (local.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday ||
            local.TimeOfDay < TimeSpan.FromHours(10) || local.TimeOfDay > TimeSpan.FromHours(16))
            return new(null, "OutsideWindow");
        if (input.PositionOpen) return new(null, "PositionOpen");
        if (input.WindowAlreadyUsed) return new(null, "WindowAlreadyUsed");
        if (input.AtrPoints <= parameters.MinimumAtrPoints) return new(null, "AtrTooLow");
        var bias = IctDailyBias.Evaluate(day, null, decisionTime);
        if (!bias.HasValue)
        {
            if (input.EarlierDay is null || !input.EarlierDay.IsAvailableAt(decisionTime))
                return new(null, "DataUnavailable");
            if (OffTick(input.EarlierDay)) throw new ArgumentException("Prix de la journée antérieure hors tick.");
            bias = IctDailyBias.Evaluate(day, input.EarlierDay, decisionTime);
        }
        if (trend.Highs is null || trend.Lows is null || trend.Highs.Count < 2 || trend.Lows.Count < 2)
            return new(null, "InsufficientSwings");
        if (trend.Highs.Concat(trend.Lows).Any(s => s is null || s.Price <= 0 || s.Price % 0.25m != 0 ||
            s.ExtremeStartUtc.Ticks % TimeSpan.FromMinutes(5).Ticks != 0 ||
            s.ConfirmedAtUtc < s.ExtremeStartUtc.AddMinutes(5) ||
            s.ConfirmedAtUtc > input.SwingTrendAvailableAtUtc || s.ExtremeStartUtc > current.OpenTimeUtc) ||
            trend.Highs.Zip(trend.Highs.Skip(1)).Any(pair => pair.First.ExtremeStartUtc >= pair.Second.ExtremeStartUtc) ||
            trend.Lows.Zip(trend.Lows.Skip(1)).Any(pair => pair.First.ExtremeStartUtc >= pair.Second.ExtremeStartUtc))
            throw new ArgumentException("Extrême ou confirmation ICT invalide.");

        var close = current.Close;
        IctEntrySide side;
        decimal risk;
        decimal[] levels;
        if (bias == IctBias.Bullish && trend.Trend == IctTrend.Bearish)
        {
            var upperWick = h4.High - Math.Max(h4.Open, h4.Close);
            if (!(h4.Low < h4.Open && close - h4.Low > parameters.WickDistanceAtr * input.AtrPoints &&
                  upperWick < parameters.OppositeWickAtr * input.AtrPoints)) return new(null, "H4Condition");
            if (!(close > trend.Highs[^1].Price || close > trend.Lows[^2].Price)) return new(null, "BreakoutMissing");
            side = IctEntrySide.Long;
            risk = close - h4.Low;
            levels = [week.High, day.High, today.High];
        }
        else if (bias == IctBias.Bearish && trend.Trend == IctTrend.Bullish)
        {
            var lowerWick = Math.Min(h4.Open, h4.Close) - h4.Low;
            if (!(h4.High > h4.Open && h4.High - close > parameters.WickDistanceAtr * input.AtrPoints &&
                  lowerWick < parameters.OppositeWickAtr * input.AtrPoints)) return new(null, "H4Condition");
            // La source Julia calcule la cassure vendeuse mais ne l'utilise pas.
            side = IctEntrySide.Short;
            risk = h4.High - close;
            levels = [week.Low, day.Low, today.Low];
        }
        else return new(null, "BiasTrendMismatch");
        if (risk <= 0) return new(null, "NonPositiveRisk");
        var distance = levels.Max(level => side == IctEntrySide.Long ? level - close : close - level);
        var ratio = distance >= parameters.LargeRewardRatio * risk ? parameters.LargeRewardRatio :
            distance >= parameters.SmallRewardRatio * risk ? parameters.SmallRewardRatio : 0m;
        return ratio == 0 ? new(null, "NoTarget") : new(new IctEntrySignal(side, risk, ratio * risk, ratio), null);
    }
}
