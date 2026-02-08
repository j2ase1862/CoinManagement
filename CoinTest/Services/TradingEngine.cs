using CoinTest.Models;

namespace CoinTest.Services;

public class TradingEngine : IDisposable
{
    private readonly UpbitApiService _upbitApi;
    private readonly UpbitWebSocketService _webSocket;
    private readonly TechnicalIndicatorService _indicatorService;
    private readonly SlmService _slmService;
    private readonly DataStorageService _dataStorage;
    private readonly MarketSentimentService _sentimentService;
    private readonly TradingSettings _tradingSettings;

    private CancellationTokenSource? _cts;
    private bool _isRunning;
    private bool _disposed;

    public event Action<string>? OnLog;
    public event Action<TickerData>? OnTickerUpdate;
    public event Action<TechnicalIndicatorResult>? OnIndicatorsUpdate;
    public event Action<TradingSignal>? OnSignalUpdate;
    public event Action<string>? OnReasoningUpdate;
    public event Action<TradeRecord>? OnTradeExecuted;
    public event Action<MarketSentiment>? OnSentimentUpdate;
    public event Action<bool>? OnRunningStateChanged;
    public event Action<bool>? OnWebSocketConnectionChanged;

    public bool IsRunning => _isRunning;

    public TradingEngine(
        UpbitApiService upbitApi,
        UpbitWebSocketService webSocket,
        TechnicalIndicatorService indicatorService,
        SlmService slmService,
        DataStorageService dataStorage,
        MarketSentimentService sentimentService,
        TradingSettings tradingSettings)
    {
        _upbitApi = upbitApi;
        _webSocket = webSocket;
        _indicatorService = indicatorService;
        _slmService = slmService;
        _dataStorage = dataStorage;
        _sentimentService = sentimentService;
        _tradingSettings = tradingSettings;

        _webSocket.OnTickerReceived += ticker => OnTickerUpdate?.Invoke(ticker);
        _webSocket.OnError += msg => OnLog?.Invoke($"[WebSocket] {msg}");
        _webSocket.OnConnectionChanged += connected => OnWebSocketConnectionChanged?.Invoke(connected);
        _slmService.OnLog += msg => OnLog?.Invoke($"[SLM] {msg}");
        _slmService.OnReasoning += reasoning => OnReasoningUpdate?.Invoke(reasoning);
        _sentimentService.OnLog += msg => OnLog?.Invoke($"[Sentiment] {msg}");
    }

    public async Task StartAsync()
    {
        if (_isRunning) return;

        _cts = new CancellationTokenSource();
        _isRunning = true;
        OnRunningStateChanged?.Invoke(true);
        OnLog?.Invoke("트레이딩 엔진이 시작되었습니다.");

        // Connect WebSocket for real-time prices
        try
        {
            await _webSocket.ConnectAsync();
            OnLog?.Invoke("WebSocket 실시간 시세 연결 완료.");
        }
        catch (Exception ex)
        {
            OnLog?.Invoke($"WebSocket 연결 실패: {ex.Message}. REST API 폴링으로 전환합니다.");
        }

        // Initialize SLM
        _slmService.Initialize();

        // Start analysis loop
        _ = Task.Run(() => AnalysisLoopAsync(_cts.Token));
    }

    public void Stop()
    {
        if (!_isRunning) return;

        _cts?.Cancel();
        _webSocket.Disconnect();
        _isRunning = false;
        OnRunningStateChanged?.Invoke(false);
        OnLog?.Invoke("트레이딩 엔진이 중지되었습니다.");
    }

    private async Task AnalysisLoopAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                OnLog?.Invoke("=== 분석 사이클 시작 ===");

                // 1. Fetch candle data
                var candles = await _upbitApi.GetMinuteCandlesAsync(
                    _tradingSettings.Market,
                    _tradingSettings.CandleMinuteUnit,
                    200);

                if (candles.Count == 0)
                {
                    OnLog?.Invoke("캔들 데이터 조회 실패. 재시도 중...");
                    await Task.Delay(10000, ct);
                    continue;
                }

                OnLog?.Invoke($"캔들 {candles.Count}개 조회 완료 ({_tradingSettings.CandleMinuteUnit}분봉).");

                // 2. Get current ticker
                var ticker = await _upbitApi.GetTickerAsync(_tradingSettings.Market);
                if (ticker != null)
                {
                    OnTickerUpdate?.Invoke(ticker);
                }

                // 3. Calculate technical indicators
                var indicators = _indicatorService.Calculate(candles, ticker);
                OnIndicatorsUpdate?.Invoke(indicators);
                OnLog?.Invoke($"지표 - RSI: {indicators.Rsi:F2}, MACD: {indicators.MacdLine:F2}, 추세: {indicators.MaTrend}");

                // 4. Fetch market sentiment (Fear/Greed + News)
                MarketSentiment? sentiment = null;
                try
                {
                    sentiment = await _sentimentService.GetSentimentAsync();
                    OnSentimentUpdate?.Invoke(sentiment);
                    OnLog?.Invoke($"심리지표 - 공포/탐욕: {sentiment.FearGreedSummary}, 뉴스: {sentiment.NewsHeadlines.Count}건");
                }
                catch (Exception ex)
                {
                    OnLog?.Invoke($"심리지표 조회 실패 (비치명적): {ex.Message}");
                }

                // 5. Get SLM analysis with full context (CoT + History + Sentiment)
                OnLog?.Invoke("SLM 사고 연쇄(CoT) 분석 요청 중...");
                var signal = await _slmService.AnalyzeAsync(indicators, sentiment);
                OnSignalUpdate?.Invoke(signal);
                OnLog?.Invoke($"신호: {signal.SignalDisplay} (신뢰도: {signal.Confidence}%) - {signal.Reason}");

                // 6. Execute trade if auto-trade enabled
                if (_tradingSettings.AutoTradeEnabled && signal.Confidence >= 60)
                {
                    await ExecuteTradeAsync(signal, indicators);
                }

                // Wait for next cycle
                OnLog?.Invoke($"다음 분석까지 {_tradingSettings.AnalysisIntervalSeconds}초 대기.");
                await Task.Delay(_tradingSettings.AnalysisIntervalSeconds * 1000, ct);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                OnLog?.Invoke($"분석 오류: {ex.Message}");
                await Task.Delay(10000, ct);
            }
        }
    }

    private async Task ExecuteTradeAsync(TradingSignal signal, TechnicalIndicatorResult indicators)
    {
        if (!_upbitApi.HasCredentials)
        {
            OnLog?.Invoke("거래 실행 불가: API 인증 정보가 설정되지 않았습니다.");
            return;
        }

        try
        {
            OrderResult? order = null;
            string side = "";

            if (signal.Signal == SignalType.Buy)
            {
                side = "bid";
                OnLog?.Invoke($"시장가 매수 주문 실행 중: {_tradingSettings.TradeAmountKrw:N0} KRW");
                order = await _upbitApi.PlaceMarketBuyOrderAsync(
                    _tradingSettings.Market,
                    _tradingSettings.TradeAmountKrw);
            }
            else if (signal.Signal == SignalType.Sell)
            {
                var accounts = await _upbitApi.GetAccountsAsync();
                var btcAccount = accounts.FirstOrDefault(a =>
                    a.Currency.Equals("BTC", StringComparison.OrdinalIgnoreCase));

                if (btcAccount != null && btcAccount.BalanceDecimal > 0)
                {
                    side = "ask";
                    OnLog?.Invoke($"시장가 매도 주문 실행 중: {btcAccount.BalanceDecimal:F8} BTC");
                    order = await _upbitApi.PlaceMarketSellOrderAsync(
                        _tradingSettings.Market,
                        btcAccount.BalanceDecimal);
                }
                else
                {
                    OnLog?.Invoke("매도 불가: BTC 잔고가 없습니다.");
                    return;
                }
            }

            if (order != null)
            {
                var trade = new TradeRecord
                {
                    Timestamp = DateTime.Now,
                    Market = _tradingSettings.Market,
                    Side = side,
                    Price = indicators.CurrentPrice,
                    Volume = decimal.TryParse(order.Volume ?? order.ExecutedVolume ?? "0", out var v) ? v : 0,
                    Amount = _tradingSettings.TradeAmountKrw,
                    SlmReason = signal.Reason,
                    OrderId = order.Uuid
                };

                _dataStorage.SaveTrade(trade);
                OnTradeExecuted?.Invoke(trade);
                OnLog?.Invoke($"거래 체결: {trade.SideDisplay} - 주문 ID: {order.Uuid}");
            }
        }
        catch (Exception ex)
        {
            OnLog?.Invoke($"거래 실행 실패: {ex.Message}");
        }
    }

    public async Task ManualBuyAsync()
    {
        if (!_upbitApi.HasCredentials)
        {
            OnLog?.Invoke("거래 실행 불가: API 인증 정보가 설정되지 않았습니다.");
            return;
        }

        OnLog?.Invoke($"수동 매수: {_tradingSettings.TradeAmountKrw:N0} KRW");
        var order = await _upbitApi.PlaceMarketBuyOrderAsync(
            _tradingSettings.Market,
            _tradingSettings.TradeAmountKrw);

        if (order != null)
        {
            var trade = new TradeRecord
            {
                Timestamp = DateTime.Now,
                Market = _tradingSettings.Market,
                Side = "bid",
                Price = 0,
                Amount = _tradingSettings.TradeAmountKrw,
                SlmReason = "수동 매수",
                OrderId = order.Uuid
            };
            _dataStorage.SaveTrade(trade);
            OnTradeExecuted?.Invoke(trade);
            OnLog?.Invoke($"수동 매수 체결: {order.Uuid}");
        }
        else
        {
            OnLog?.Invoke("수동 매수 실패.");
        }
    }

    public async Task ManualSellAsync()
    {
        if (!_upbitApi.HasCredentials)
        {
            OnLog?.Invoke("거래 실행 불가: API 인증 정보가 설정되지 않았습니다.");
            return;
        }

        var accounts = await _upbitApi.GetAccountsAsync();
        var btcAccount = accounts.FirstOrDefault(a =>
            a.Currency.Equals("BTC", StringComparison.OrdinalIgnoreCase));

        if (btcAccount == null || btcAccount.BalanceDecimal <= 0)
        {
            OnLog?.Invoke("매도 불가: BTC 잔고가 없습니다.");
            return;
        }

        OnLog?.Invoke($"수동 매도: {btcAccount.BalanceDecimal:F8} BTC");
        var order = await _upbitApi.PlaceMarketSellOrderAsync(
            _tradingSettings.Market,
            btcAccount.BalanceDecimal);

        if (order != null)
        {
            var trade = new TradeRecord
            {
                Timestamp = DateTime.Now,
                Market = _tradingSettings.Market,
                Side = "ask",
                Price = 0,
                Amount = 0,
                SlmReason = "수동 매도",
                OrderId = order.Uuid
            };
            _dataStorage.SaveTrade(trade);
            OnTradeExecuted?.Invoke(trade);
            OnLog?.Invoke($"수동 매도 체결: {order.Uuid}");
        }
        else
        {
            OnLog?.Invoke("수동 매도 실패.");
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        Stop();
        _cts?.Dispose();
        _webSocket.Dispose();
        _dataStorage.Dispose();
        GC.SuppressFinalize(this);
    }
}
