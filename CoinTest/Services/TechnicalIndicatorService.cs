using CoinTest.Models;

namespace CoinTest.Services;

public class TechnicalIndicatorService
{
    public TechnicalIndicatorResult Calculate(List<CandleData> candles, TickerData? ticker)
    {
        if (candles.Count == 0)
            return new TechnicalIndicatorResult();

        // Candles come newest-first from Upbit, reverse for chronological order
        var ordered = candles.OrderBy(c => c.Timestamp).ToList();
        var closes = ordered.Select(c => c.TradePrice).ToList();

        var result = new TechnicalIndicatorResult
        {
            CurrentPrice = ticker?.TradePrice ?? closes.Last(),
            ChangeRate = ticker?.SignedChangeRate ?? 0m,
            Volume24h = ticker?.AccTradeVolume24h ?? 0m,
            Rsi = CalculateRsi(closes, 14),
            Ma5 = CalculateSma(closes, 5),
            Ma20 = CalculateSma(closes, 20),
            Ma60 = CalculateSma(closes, 60)
        };

        var (macdLine, signalLine, histogram) = CalculateMacd(closes);
        result.MacdLine = macdLine;
        result.SignalLine = signalLine;
        result.MacdHistogram = histogram;

        return result;
    }

    private static decimal CalculateRsi(List<decimal> closes, int period)
    {
        if (closes.Count < period + 1)
            return 50m; // Default neutral

        var gains = new List<decimal>();
        var losses = new List<decimal>();

        for (int i = 1; i < closes.Count; i++)
        {
            var change = closes[i] - closes[i - 1];
            gains.Add(change > 0 ? change : 0);
            losses.Add(change < 0 ? -change : 0);
        }

        // Initial averages
        decimal avgGain = gains.Take(period).Average();
        decimal avgLoss = losses.Take(period).Average();

        // Smoothed averages (Wilder's method)
        for (int i = period; i < gains.Count; i++)
        {
            avgGain = (avgGain * (period - 1) + gains[i]) / period;
            avgLoss = (avgLoss * (period - 1) + losses[i]) / period;
        }

        if (avgLoss == 0)
            return 100m;

        var rs = avgGain / avgLoss;
        return Math.Round(100m - (100m / (1m + rs)), 2);
    }

    private static decimal CalculateSma(List<decimal> data, int period)
    {
        if (data.Count < period)
            return data.Count > 0 ? data.Average() : 0;

        return Math.Round(data.TakeLast(period).Average(), 0);
    }

    private static decimal CalculateEma(List<decimal> data, int period)
    {
        if (data.Count == 0) return 0;
        if (data.Count < period)
            return data.Average();

        decimal multiplier = 2m / (period + 1);
        decimal ema = data.Take(period).Average();

        for (int i = period; i < data.Count; i++)
        {
            ema = (data[i] - ema) * multiplier + ema;
        }

        return ema;
    }

    private static (decimal macdLine, decimal signalLine, decimal histogram) CalculateMacd(
        List<decimal> closes, int fast = 12, int slow = 26, int signal = 9)
    {
        if (closes.Count < slow + signal)
            return (0, 0, 0);

        // Calculate MACD line values for signal line computation
        var macdValues = new List<decimal>();
        for (int i = slow; i <= closes.Count; i++)
        {
            var subset = closes.Take(i).ToList();
            var emaFast = CalculateEma(subset, fast);
            var emaSlow = CalculateEma(subset, slow);
            macdValues.Add(emaFast - emaSlow);
        }

        var macdLine = macdValues.Last();
        var signalLine = CalculateEma(macdValues, signal);
        var histogram = macdLine - signalLine;

        return (Math.Round(macdLine, 2), Math.Round(signalLine, 2), Math.Round(histogram, 2));
    }
}
