namespace CoinTest.Models;

public enum SignalType
{
    Wait,
    Buy,
    Sell
}

public class TradingSignal
{
    public SignalType Signal { get; set; } = SignalType.Wait;
    public string Reason { get; set; } = string.Empty;
    public string Reasoning { get; set; } = string.Empty;
    public int Confidence { get; set; }
    public DateTime Timestamp { get; set; } = DateTime.Now;

    public string SignalDisplay => Signal switch
    {
        SignalType.Buy => "매수",
        SignalType.Sell => "매도",
        _ => "대기"
    };
}
