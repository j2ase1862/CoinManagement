using System.Text.Json.Serialization;

namespace CoinTest.Models;

public class OrderResult
{
    [JsonPropertyName("uuid")]
    public string Uuid { get; set; } = string.Empty;

    [JsonPropertyName("side")]
    public string Side { get; set; } = string.Empty;

    [JsonPropertyName("ord_type")]
    public string OrdType { get; set; } = string.Empty;

    [JsonPropertyName("price")]
    public string? Price { get; set; }

    [JsonPropertyName("state")]
    public string State { get; set; } = string.Empty;

    [JsonPropertyName("market")]
    public string Market { get; set; } = string.Empty;

    [JsonPropertyName("volume")]
    public string? Volume { get; set; }

    [JsonPropertyName("remaining_volume")]
    public string? RemainingVolume { get; set; }

    [JsonPropertyName("executed_volume")]
    public string? ExecutedVolume { get; set; }

    [JsonPropertyName("created_at")]
    public string CreatedAt { get; set; } = string.Empty;
}
