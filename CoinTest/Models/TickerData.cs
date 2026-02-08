using System.Text.Json.Serialization;

namespace CoinTest.Models;

public class TickerData
{
    [JsonPropertyName("market")]
    public string Market { get; set; } = string.Empty;

    [JsonPropertyName("trade_price")]
    public decimal TradePrice { get; set; }

    [JsonPropertyName("opening_price")]
    public decimal OpeningPrice { get; set; }

    [JsonPropertyName("high_price")]
    public decimal HighPrice { get; set; }

    [JsonPropertyName("low_price")]
    public decimal LowPrice { get; set; }

    [JsonPropertyName("prev_closing_price")]
    public decimal PrevClosingPrice { get; set; }

    [JsonPropertyName("signed_change_price")]
    public decimal SignedChangePrice { get; set; }

    [JsonPropertyName("signed_change_rate")]
    public decimal SignedChangeRate { get; set; }

    [JsonPropertyName("acc_trade_price_24h")]
    public decimal AccTradePrice24h { get; set; }

    [JsonPropertyName("acc_trade_volume_24h")]
    public decimal AccTradeVolume24h { get; set; }

    [JsonPropertyName("highest_52_week_price")]
    public decimal Highest52WeekPrice { get; set; }

    [JsonPropertyName("lowest_52_week_price")]
    public decimal Lowest52WeekPrice { get; set; }

    [JsonPropertyName("timestamp")]
    public long Timestamp { get; set; }
}
