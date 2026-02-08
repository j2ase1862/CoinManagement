using System.Net.Http;
using System.Text.Json;
using CoinTest.Models;

namespace CoinTest.Services;

public class MarketSentimentService
{
    private static readonly HttpClient _httpClient = new() { Timeout = TimeSpan.FromSeconds(10) };
    private MarketSentiment _cachedSentiment = new();
    private DateTime _lastFetchTime = DateTime.MinValue;
    private readonly TimeSpan _cacheInterval = TimeSpan.FromMinutes(10);

    public event Action<string>? OnLog;

    public async Task<MarketSentiment> GetSentimentAsync()
    {
        if (DateTime.Now - _lastFetchTime < _cacheInterval && _cachedSentiment.FearGreedIndex > 0)
            return _cachedSentiment;

        var sentiment = new MarketSentiment();

        // Fetch Fear & Greed Index and news in parallel
        var fearGreedTask = FetchFearGreedIndexAsync(sentiment);
        var newsTask = FetchCryptoNewsAsync(sentiment);

        await Task.WhenAll(fearGreedTask, newsTask);

        sentiment.FetchedAt = DateTime.Now;
        _cachedSentiment = sentiment;
        _lastFetchTime = DateTime.Now;

        return sentiment;
    }

    private async Task FetchFearGreedIndexAsync(MarketSentiment sentiment)
    {
        try
        {
            var response = await _httpClient.GetStringAsync("https://api.alternative.me/fng/?limit=1");
            using var doc = JsonDocument.Parse(response);
            var data = doc.RootElement.GetProperty("data")[0];

            sentiment.FearGreedIndex = int.Parse(data.GetProperty("value").GetString() ?? "50");
            sentiment.FearGreedLabel = data.GetProperty("value_classification").GetString() ?? "Neutral";

            OnLog?.Invoke($"공포/탐욕 지수: {sentiment.FearGreedSummary}");
        }
        catch (Exception ex)
        {
            OnLog?.Invoke($"공포/탐욕 지수 조회 실패: {ex.Message}");
            sentiment.FearGreedIndex = 50;
            sentiment.FearGreedLabel = "조회 불가";
        }
    }

    private async Task FetchCryptoNewsAsync(MarketSentiment sentiment)
    {
        try
        {
            // Use CryptoPanic free API for crypto news headlines
            var response = await _httpClient.GetStringAsync(
                "https://cryptopanic.com/api/free/v1/posts/?auth_token=free&currencies=BTC&kind=news&limit=5");

            using var doc = JsonDocument.Parse(response);

            if (doc.RootElement.TryGetProperty("results", out var results))
            {
                foreach (var item in results.EnumerateArray().Take(5))
                {
                    if (item.TryGetProperty("title", out var title))
                    {
                        sentiment.NewsHeadlines.Add(title.GetString() ?? "");
                    }
                }
            }

            OnLog?.Invoke($"뉴스 헤드라인 {sentiment.NewsHeadlines.Count}건 조회 완료.");
        }
        catch
        {
            // Fallback: try alternative simple approach
            try
            {
                var response = await _httpClient.GetStringAsync(
                    "https://min-api.cryptocompare.com/data/v2/news/?lang=EN&categories=BTC&limit=5");

                using var doc = JsonDocument.Parse(response);
                if (doc.RootElement.TryGetProperty("Data", out var data))
                {
                    foreach (var item in data.EnumerateArray().Take(5))
                    {
                        if (item.TryGetProperty("title", out var title))
                        {
                            sentiment.NewsHeadlines.Add(title.GetString() ?? "");
                        }
                    }
                }
                OnLog?.Invoke($"뉴스 헤드라인 {sentiment.NewsHeadlines.Count}건 조회 완료 (대체 소스).");
            }
            catch (Exception ex2)
            {
                OnLog?.Invoke($"뉴스 조회 실패: {ex2.Message}");
                sentiment.NewsHeadlines.Add("(뉴스 조회 불가 - 기술적 분석만 사용)");
            }
        }
    }
}
