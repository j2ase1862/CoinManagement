using System.Text.Json.Serialization;

namespace CoinTest.Models;

public class CandleData
{
    [JsonPropertyName("market")]
    public string Market { get; set; } = string.Empty;

    [JsonPropertyName("candle_date_time_utc")]
    public string CandleDateTimeUtc { get; set; } = string.Empty;

    [JsonPropertyName("candle_date_time_kst")]
    public string CandleDateTimeKst { get; set; } = string.Empty;

    [JsonPropertyName("opening_price")]
    public decimal OpeningPrice { get; set; }

    [JsonPropertyName("high_price")]
    public decimal HighPrice { get; set; }

    [JsonPropertyName("low_price")]
    public decimal LowPrice { get; set; }

    [JsonPropertyName("trade_price")]
    public decimal TradePrice { get; set; }

    [JsonPropertyName("timestamp")]
    public long Timestamp { get; set; }

    [JsonPropertyName("candle_acc_trade_price")]
    public decimal CandleAccTradePrice { get; set; }

    [JsonPropertyName("candle_acc_trade_volume")]
    public decimal CandleAccTradeVolume { get; set; }

    [JsonPropertyName("unit")]
    public int Unit { get; set; }
}
