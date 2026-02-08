using System.IdentityModel.Tokens.Jwt;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using CoinTest.Models;
using Microsoft.IdentityModel.Tokens;
using RestSharp;

namespace CoinTest.Services;

public class UpbitApiService
{
    private const string BaseUrl = "https://api.upbit.com/v1";
    private readonly string _accessKey;
    private readonly string _secretKey;
    private readonly RestClient _client;

    public UpbitApiService(string accessKey, string secretKey)
    {
        _accessKey = accessKey;
        _secretKey = secretKey;
        _client = new RestClient(BaseUrl);
    }

    private string GenerateJwtToken(string? queryString = null)
    {
        var securityKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_secretKey));
        var credentials = new SigningCredentials(securityKey, SecurityAlgorithms.HmacSha256);

        var payload = new JwtPayload
        {
            { "access_key", _accessKey },
            { "nonce", Guid.NewGuid().ToString() },
            { "timestamp", DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() }
        };

        if (!string.IsNullOrEmpty(queryString))
        {
            var queryHash = SHA512Hash(queryString);
            payload.Add("query_hash", queryHash);
            payload.Add("query_hash_alg", "SHA512");
        }

        var header = new JwtHeader(credentials);
        var token = new JwtSecurityToken(header, payload);
        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    private static string SHA512Hash(string input)
    {
        var bytes = SHA512.HashData(Encoding.UTF8.GetBytes(input));
        return Convert.ToHexStringLower(bytes);
    }

    public async Task<List<AccountInfo>> GetAccountsAsync()
    {
        var request = new RestRequest("/accounts", Method.Get);
        request.AddHeader("Authorization", $"Bearer {GenerateJwtToken()}");

        var response = await _client.ExecuteAsync(request);
        if (!response.IsSuccessful || string.IsNullOrEmpty(response.Content))
            return [];

        return JsonSerializer.Deserialize<List<AccountInfo>>(response.Content) ?? [];
    }

    public async Task<List<CandleData>> GetMinuteCandlesAsync(string market, int unit = 5, int count = 200)
    {
        var queryString = $"market={market}&count={count}";
        var request = new RestRequest($"/candles/minutes/{unit}", Method.Get);
        request.AddQueryParameter("market", market);
        request.AddQueryParameter("count", count.ToString());

        var response = await _client.ExecuteAsync(request);
        if (!response.IsSuccessful || string.IsNullOrEmpty(response.Content))
            return [];

        return JsonSerializer.Deserialize<List<CandleData>>(response.Content) ?? [];
    }

    public async Task<TickerData?> GetTickerAsync(string market)
    {
        var request = new RestRequest("/ticker", Method.Get);
        request.AddQueryParameter("markets", market);

        var response = await _client.ExecuteAsync(request);
        if (!response.IsSuccessful || string.IsNullOrEmpty(response.Content))
            return null;

        var tickers = JsonSerializer.Deserialize<List<TickerData>>(response.Content);
        return tickers?.FirstOrDefault();
    }

    public async Task<OrderResult?> PlaceOrderAsync(string market, string side, decimal volume, decimal price)
    {
        var body = new Dictionary<string, string>
        {
            { "market", market },
            { "side", side },
            { "volume", volume.ToString("G") },
            { "price", price.ToString("G") },
            { "ord_type", "limit" }
        };

        var queryString = string.Join("&", body.Select(kv => $"{kv.Key}={kv.Value}"));
        var token = GenerateJwtToken(queryString);

        var request = new RestRequest("/orders", Method.Post);
        request.AddHeader("Authorization", $"Bearer {token}");
        request.AddJsonBody(body);

        var response = await _client.ExecuteAsync(request);
        if (!response.IsSuccessful || string.IsNullOrEmpty(response.Content))
            return null;

        return JsonSerializer.Deserialize<OrderResult>(response.Content);
    }

    public async Task<OrderResult?> PlaceMarketBuyOrderAsync(string market, decimal krwAmount)
    {
        var body = new Dictionary<string, string>
        {
            { "market", market },
            { "side", "bid" },
            { "price", krwAmount.ToString("G") },
            { "ord_type", "price" }
        };

        var queryString = string.Join("&", body.Select(kv => $"{kv.Key}={kv.Value}"));
        var token = GenerateJwtToken(queryString);

        var request = new RestRequest("/orders", Method.Post);
        request.AddHeader("Authorization", $"Bearer {token}");
        request.AddJsonBody(body);

        var response = await _client.ExecuteAsync(request);
        if (!response.IsSuccessful || string.IsNullOrEmpty(response.Content))
            return null;

        return JsonSerializer.Deserialize<OrderResult>(response.Content);
    }

    public async Task<OrderResult?> PlaceMarketSellOrderAsync(string market, decimal volume)
    {
        var body = new Dictionary<string, string>
        {
            { "market", market },
            { "side", "ask" },
            { "volume", volume.ToString("G") },
            { "ord_type", "market" }
        };

        var queryString = string.Join("&", body.Select(kv => $"{kv.Key}={kv.Value}"));
        var token = GenerateJwtToken(queryString);

        var request = new RestRequest("/orders", Method.Post);
        request.AddHeader("Authorization", $"Bearer {token}");
        request.AddJsonBody(body);

        var response = await _client.ExecuteAsync(request);
        if (!response.IsSuccessful || string.IsNullOrEmpty(response.Content))
            return null;

        return JsonSerializer.Deserialize<OrderResult>(response.Content);
    }

    public bool HasCredentials => !string.IsNullOrEmpty(_accessKey) && !string.IsNullOrEmpty(_secretKey);
}
