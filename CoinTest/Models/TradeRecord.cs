namespace CoinTest.Models;

public class TradeRecord
{
    public int Id { get; set; }
    public DateTime Timestamp { get; set; }
    public string Market { get; set; } = string.Empty;
    public string Side { get; set; } = string.Empty;
    public decimal Price { get; set; }
    public decimal Volume { get; set; }
    public decimal Amount { get; set; }
    public string SlmReason { get; set; } = string.Empty;
    public string OrderId { get; set; } = string.Empty;

    public string SideDisplay => Side.Equals("bid", StringComparison.OrdinalIgnoreCase) ? "매수" : "매도";
    public string TimestampDisplay => Timestamp.ToString("MM-dd HH:mm:ss");
    public string AmountDisplay => $"{Amount:N0} KRW";
}
