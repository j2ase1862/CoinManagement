namespace CoinTest.Models;

public class UpbitSettings
{
    public string AccessKey { get; set; } = string.Empty;
    public string SecretKey { get; set; } = string.Empty;
}

public class OllamaSettings
{
    public string Endpoint { get; set; } = "http://localhost:11434";
    public string Model { get; set; } = "phi3";
}

public class TradingSettings
{
    public string Market { get; set; } = "KRW-BTC";
    public decimal TradeAmountKrw { get; set; } = 10000m;
    public int CandleMinuteUnit { get; set; } = 5;
    public int AnalysisIntervalSeconds { get; set; } = 60;
    public bool AutoTradeEnabled { get; set; } = false;
}
