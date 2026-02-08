using System.Text.Json.Serialization;

namespace CoinTest.Models;

public class AccountInfo
{
    [JsonPropertyName("currency")]
    public string Currency { get; set; } = string.Empty;

    [JsonPropertyName("balance")]
    public string Balance { get; set; } = "0";

    [JsonPropertyName("locked")]
    public string Locked { get; set; } = "0";

    [JsonPropertyName("avg_buy_price")]
    public string AvgBuyPrice { get; set; } = "0";

    [JsonPropertyName("avg_buy_price_modified")]
    public bool AvgBuyPriceModified { get; set; }

    [JsonPropertyName("unit_currency")]
    public string UnitCurrency { get; set; } = "KRW";

    public decimal BalanceDecimal => decimal.TryParse(Balance, out var v) ? v : 0m;
    public decimal LockedDecimal => decimal.TryParse(Locked, out var v) ? v : 0m;
    public decimal AvgBuyPriceDecimal => decimal.TryParse(AvgBuyPrice, out var v) ? v : 0m;
}
