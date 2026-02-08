using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Data;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CoinTest.Models;
using CoinTest.Services;
using Microsoft.Extensions.Configuration;

namespace CoinTest.ViewModels;

public partial class MainViewModel : ObservableObject, IDisposable
{
    private TradingEngine? _engine;
    private readonly Dispatcher _dispatcher;
    private bool _disposed;
    private readonly object _logLock = new();
    private readonly object _slmLock = new();
    private readonly object _tradeLock = new();

    // Market Data
    [ObservableProperty] private string _market = "KRW-BTC";
    [ObservableProperty] private decimal _currentPrice;
    [ObservableProperty] private decimal _changeRate;
    [ObservableProperty] private string _changeRateText = "0.00%";
    [ObservableProperty] private decimal _volume24h;
    [ObservableProperty] private bool _isWebSocketConnected;

    // Technical Indicators
    [ObservableProperty] private decimal _rsiValue;
    [ObservableProperty] private string _rsiStatus = "없음";
    [ObservableProperty] private decimal _macdLine;
    [ObservableProperty] private decimal _signalLine;
    [ObservableProperty] private decimal _macdHistogram;
    [ObservableProperty] private string _macdStatus = "없음";
    [ObservableProperty] private decimal _ma5;
    [ObservableProperty] private decimal _ma20;
    [ObservableProperty] private decimal _ma60;
    [ObservableProperty] private string _maTrend = "없음";

    // Market Sentiment
    [ObservableProperty] private string _fearGreedText = "없음";
    [ObservableProperty] private int _fearGreedValue;

    // Trading Signal
    [ObservableProperty] private string _currentSignal = "대기";
    [ObservableProperty] private int _signalConfidence;
    [ObservableProperty] private string _signalReason = "분석 대기 중...";

    // State
    [ObservableProperty] private bool _isRunning;
    [ObservableProperty] private bool _isNotRunning = true;

    // Settings
    [ObservableProperty] private string _accessKey = string.Empty;
    [ObservableProperty] private string _secretKey = string.Empty;
    [ObservableProperty] private string _ollamaEndpoint = "http://localhost:11434";
    [ObservableProperty] private string _ollamaModel = "qwen2.5:3b";
    [ObservableProperty] private string _tradingMarket = "KRW-BTC";
    [ObservableProperty] private decimal _tradeAmount = 10000m;
    [ObservableProperty] private int _analysisInterval = 60;
    [ObservableProperty] private bool _autoTradeEnabled;
    [ObservableProperty] private bool _isSettingsVisible;

    // Collections
    public ObservableCollection<string> LogMessages { get; } = [];
    public ObservableCollection<string> SlmMessages { get; } = [];
    public ObservableCollection<TradeRecord> TradeLogs { get; } = [];

    public MainViewModel()
    {
        _dispatcher = Application.Current.Dispatcher;
        BindingOperations.EnableCollectionSynchronization(LogMessages, _logLock);
        BindingOperations.EnableCollectionSynchronization(SlmMessages, _slmLock);
        BindingOperations.EnableCollectionSynchronization(TradeLogs, _tradeLock);
        LoadSettings();
    }

    private void LoadSettings()
    {
        try
        {
            var config = new ConfigurationBuilder()
                .SetBasePath(AppDomain.CurrentDomain.BaseDirectory)
                .AddJsonFile("appsettings.json", optional: true)
                .Build();

            AccessKey = config["Upbit:AccessKey"] ?? "";
            SecretKey = config["Upbit:SecretKey"] ?? "";
            OllamaEndpoint = config["Ollama:Endpoint"] ?? "http://localhost:11434";
            OllamaModel = config["Ollama:Model"] ?? "phi3";
            TradingMarket = config["Trading:Market"] ?? "KRW-BTC";

            if (decimal.TryParse(config["Trading:TradeAmountKrw"], out var amount))
                TradeAmount = amount;
            if (int.TryParse(config["Trading:AnalysisIntervalSeconds"], out var interval))
                AnalysisInterval = interval;
            if (bool.TryParse(config["Trading:AutoTradeEnabled"], out var autoTrade))
                AutoTradeEnabled = autoTrade;

            Market = TradingMarket;
        }
        catch (Exception ex)
        {
            AddLog($"설정 로드 실패: {ex.Message}");
        }
    }

    [RelayCommand]
    private async Task StartTradingAsync()
    {
        if (IsRunning) return;

        try
        {
            var upbitApi = new UpbitApiService(AccessKey, SecretKey);
            var webSocket = new UpbitWebSocketService(TradingMarket);
            var indicatorService = new TechnicalIndicatorService();
            var slmService = new SlmService(OllamaEndpoint, OllamaModel);
            var dataStorage = new DataStorageService();
            var sentimentService = new MarketSentimentService();
            var tradingSettings = new TradingSettings
            {
                Market = TradingMarket,
                TradeAmountKrw = TradeAmount,
                AnalysisIntervalSeconds = AnalysisInterval,
                AutoTradeEnabled = AutoTradeEnabled
            };

            _engine = new TradingEngine(
                upbitApi, webSocket, indicatorService,
                slmService, dataStorage, sentimentService, tradingSettings);

            // Wire up events
            _engine.OnLog += msg => AddLog(msg);
            _engine.OnTickerUpdate += OnTickerReceived;
            _engine.OnIndicatorsUpdate += OnIndicatorsReceived;
            _engine.OnSignalUpdate += OnSignalReceived;
            _engine.OnReasoningUpdate += OnReasoningReceived;
            _engine.OnTradeExecuted += OnTradeReceived;
            _engine.OnSentimentUpdate += OnSentimentReceived;
            _engine.OnRunningStateChanged += running => _dispatcher.InvokeAsync(() =>
            {
                IsRunning = running;
                IsNotRunning = !running;
            });
            _engine.OnWebSocketConnectionChanged += connected => _dispatcher.InvokeAsync(() =>
            {
                IsWebSocketConnected = connected;
            });

            // Load trade history
            var recentTrades = dataStorage.GetRecentTrades();
            await _dispatcher.InvokeAsync(() =>
            {
                lock (_tradeLock)
                {
                    TradeLogs.Clear();
                    foreach (var trade in recentTrades)
                        TradeLogs.Add(trade);
                }
            });

            await _engine.StartAsync();
            Market = TradingMarket;
        }
        catch (Exception ex)
        {
            AddLog($"시작 실패: {ex.Message}");
        }
    }

    [RelayCommand]
    private void StopTrading()
    {
        _engine?.Stop();
    }

    [RelayCommand]
    private async Task ManualBuyAsync()
    {
        if (_engine == null)
        {
            AddLog("엔진이 시작되지 않았습니다.");
            return;
        }
        await _engine.ManualBuyAsync();
    }

    [RelayCommand]
    private async Task ManualSellAsync()
    {
        if (_engine == null)
        {
            AddLog("엔진이 시작되지 않았습니다.");
            return;
        }
        await _engine.ManualSellAsync();
    }

    [RelayCommand]
    private void ToggleSettings()
    {
        IsSettingsVisible = !IsSettingsVisible;
    }

    [RelayCommand]
    private void ClearLogs()
    {
        LogMessages.Clear();
        SlmMessages.Clear();
    }

    private void OnTickerReceived(TickerData ticker)
    {
        _dispatcher.InvokeAsync(() =>
        {
            CurrentPrice = ticker.TradePrice;
            ChangeRate = ticker.SignedChangeRate;
            ChangeRateText = $"{ticker.SignedChangeRate:P2}";
            Volume24h = ticker.AccTradeVolume24h;
        });
    }

    private void OnIndicatorsReceived(TechnicalIndicatorResult indicators)
    {
        _dispatcher.InvokeAsync(() =>
        {
            RsiValue = indicators.Rsi;
            RsiStatus = indicators.RsiStatus;
            MacdLine = indicators.MacdLine;
            SignalLine = indicators.SignalLine;
            MacdHistogram = indicators.MacdHistogram;
            MacdStatus = indicators.MacdStatus;
            Ma5 = indicators.Ma5;
            Ma20 = indicators.Ma20;
            Ma60 = indicators.Ma60;
            MaTrend = indicators.MaTrend;
        });
    }

    private void OnSignalReceived(TradingSignal signal)
    {
        _dispatcher.InvokeAsync(() =>
        {
            CurrentSignal = signal.SignalDisplay;
            SignalConfidence = signal.Confidence;
            SignalReason = signal.Reason;

            // Add signal summary to SLM panel
            AddSlmMessage($"--- [{signal.Timestamp:HH:mm:ss}] 판단: {signal.SignalDisplay} ({signal.Confidence}%) ---");
            AddSlmMessage($"요약: {signal.Reason}");
            AddSlmMessage("");
        });
    }

    private void OnReasoningReceived(string reasoning)
    {
        _dispatcher.InvokeAsync(() =>
        {
            AddSlmMessage($"[{DateTime.Now:HH:mm:ss}] SLM 사고 연쇄(CoT):");

            // Display reasoning step by step for readability
            var lines = reasoning.Split('\n', StringSplitOptions.RemoveEmptyEntries);
            foreach (var line in lines)
            {
                AddSlmMessage($"  {line.Trim()}");
            }
            AddSlmMessage("");
        });
    }

    private void OnSentimentReceived(MarketSentiment sentiment)
    {
        _dispatcher.InvokeAsync(() =>
        {
            FearGreedText = sentiment.FearGreedSummary;
            FearGreedValue = sentiment.FearGreedIndex;
        });
    }

    private void OnTradeReceived(TradeRecord trade)
    {
        _dispatcher.InvokeAsync(() =>
        {
            lock (_tradeLock)
            {
                TradeLogs.Insert(0, trade);
            }
        });
    }

    private void AddLog(string message)
    {
        _dispatcher.InvokeAsync(() =>
        {
            lock (_logLock)
            {
                var timestamped = $"[{DateTime.Now:HH:mm:ss}] {message}";
                LogMessages.Add(timestamped);

                while (LogMessages.Count > 500)
                    LogMessages.RemoveAt(0);
            }
        });
    }

    private void AddSlmMessage(string message)
    {
        lock (_slmLock)
        {
            SlmMessages.Add(message);
            while (SlmMessages.Count > 300)
                SlmMessages.RemoveAt(0);
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _engine?.Dispose();
        GC.SuppressFinalize(this);
    }
}
