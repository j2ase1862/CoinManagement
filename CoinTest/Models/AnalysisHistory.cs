namespace CoinTest.Models;

public class AnalysisHistory
{
    public DateTime Timestamp { get; set; }
    public SignalType Signal { get; set; }
    public int Confidence { get; set; }
    public string Reason { get; set; } = string.Empty;
    public string Reasoning { get; set; } = string.Empty;
    public decimal PriceAtAnalysis { get; set; }
    public decimal PriceChangeAfter { get; set; }

    public string Summary =>
        $"[{Timestamp:HH:mm}] {Signal} (신뢰도:{Confidence}%) {PriceAtAnalysis:N0} KRW → {PriceChangeAfter:+0.00;-0.00;0}%";
}

public class MarketSentiment
{
    public int FearGreedIndex { get; set; }
    public string FearGreedLabel { get; set; } = "N/A";
    public List<string> NewsHeadlines { get; set; } = [];
    public DateTime FetchedAt { get; set; } = DateTime.Now;

    public string FearGreedSummary => $"{FearGreedIndex}/100 ({FearGreedLabel})";
}
