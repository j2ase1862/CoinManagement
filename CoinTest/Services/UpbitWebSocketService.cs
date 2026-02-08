using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using CoinTest.Models;
using Websocket.Client;

namespace CoinTest.Services;

public class UpbitWebSocketService : IDisposable
{
    private WebsocketClient? _client;
    private readonly string _market;
    private bool _disposed;

    public event Action<TickerData>? OnTickerReceived;
    public event Action<string>? OnError;
    public event Action<bool>? OnConnectionChanged;

    public UpbitWebSocketService(string market)
    {
        _market = market;
    }

    public async Task ConnectAsync()
    {
        var url = new Uri("wss://api.upbit.com/websocket/v1");
        _client = new WebsocketClient(url)
        {
            ReconnectTimeout = TimeSpan.FromSeconds(30),
            ErrorReconnectTimeout = TimeSpan.FromSeconds(10)
        };

        _client.ReconnectionHappened.Subscribe(info =>
        {
            OnConnectionChanged?.Invoke(true);
            SendSubscription();
        });

        _client.DisconnectionHappened.Subscribe(info =>
        {
            OnConnectionChanged?.Invoke(false);
        });

        _client.MessageReceived.Subscribe(msg =>
        {
            try
            {
                string json;
                if (msg.MessageType == WebSocketMessageType.Binary && msg.Binary != null)
                {
                    json = Encoding.UTF8.GetString(msg.Binary);
                }
                else if (msg.Text != null)
                {
                    json = msg.Text;
                }
                else
                {
                    return;
                }

                var ticker = ParseWebSocketTicker(json);
                if (ticker != null)
                {
                    OnTickerReceived?.Invoke(ticker);
                }
            }
            catch (Exception ex)
            {
                OnError?.Invoke($"WebSocket 파싱 오류: {ex.Message}");
            }
        });

        await _client.Start();
    }

    private void SendSubscription()
    {
        var subscription = JsonSerializer.Serialize(new object[]
        {
            new { ticket = Guid.NewGuid().ToString() },
            new { type = "ticker", codes = new[] { _market }, isOnlyRealtime = true }
        });

        _client?.Send(subscription);
    }

    private static TickerData? ParseWebSocketTicker(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;

            return new TickerData
            {
                Market = root.TryGetProperty("code", out var code) ? code.GetString() ?? "" : "",
                TradePrice = root.TryGetProperty("trade_price", out var tp) ? tp.GetDecimal() : 0,
                OpeningPrice = root.TryGetProperty("opening_price", out var op) ? op.GetDecimal() : 0,
                HighPrice = root.TryGetProperty("high_price", out var hp) ? hp.GetDecimal() : 0,
                LowPrice = root.TryGetProperty("low_price", out var lp) ? lp.GetDecimal() : 0,
                PrevClosingPrice = root.TryGetProperty("prev_closing_price", out var pcp) ? pcp.GetDecimal() : 0,
                SignedChangeRate = root.TryGetProperty("signed_change_rate", out var scr) ? scr.GetDecimal() : 0,
                SignedChangePrice = root.TryGetProperty("signed_change_price", out var scp) ? scp.GetDecimal() : 0,
                AccTradePrice24h = root.TryGetProperty("acc_trade_price_24h", out var atp) ? atp.GetDecimal() : 0,
                AccTradeVolume24h = root.TryGetProperty("acc_trade_volume_24h", out var atv) ? atv.GetDecimal() : 0,
                Timestamp = root.TryGetProperty("timestamp", out var ts) ? ts.GetInt64() : 0
            };
        }
        catch
        {
            return null;
        }
    }

    public void Disconnect()
    {
        _client?.Stop(WebSocketCloseStatus.NormalClosure, "사용자 연결 해제");
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _client?.Dispose();
        GC.SuppressFinalize(this);
    }
}
