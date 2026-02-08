using System.ComponentModel;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using CoinTest.Models;
using Microsoft.SemanticKernel;
using Microsoft.SemanticKernel.ChatCompletion;
using Microsoft.SemanticKernel.Connectors.OpenAI;

namespace CoinTest.Services;

public class SlmService
{
    private Kernel? _kernel;
    private readonly string _endpoint;
    private readonly string _model;

    // Analysis history for time-series context
    private readonly List<AnalysisHistory> _history = [];
    private const int MaxHistoryCount = 10;

    public event Action<string>? OnLog;
    public event Action<string>? OnReasoning;

    public SlmService(string endpoint, string model)
    {
        _endpoint = endpoint;
        _model = model;
    }

    public void Initialize()
    {
        try
        {
            var httpClient = new HttpClient { Timeout = TimeSpan.FromMinutes(5) };
            var builder = Kernel.CreateBuilder();

            #pragma warning disable SKEXP0010
            builder.AddOpenAIChatCompletion(
                modelId: _model,
                apiKey: "ollama",
                endpoint: new Uri($"{_endpoint}/v1"),
                httpClient: httpClient);
            #pragma warning restore SKEXP0010

            // Register TechnicalAnalysis plugin for function calling
            builder.Plugins.AddFromObject(new TradingAnalysisPlugin(), "TradingTools");

            _kernel = builder.Build();
            OnLog?.Invoke($"SLM 초기화 완료: {_model} ({_endpoint}, 플러그인 포함)");
        }
        catch (Exception ex)
        {
            OnLog?.Invoke($"SLM 초기화 실패: {ex.Message}");
        }
    }

    public async Task<TradingSignal> AnalyzeAsync(
        TechnicalIndicatorResult indicators,
        MarketSentiment? sentiment = null)
    {
        if (_kernel == null)
        {
            return new TradingSignal
            {
                Signal = SignalType.Wait,
                Reason = "SLM이 초기화되지 않았습니다. Ollama 연결을 확인하세요.",
                Confidence = 0
            };
        }

        var prompt = BuildChainOfThoughtPrompt(indicators, sentiment);
        OnLog?.Invoke($"SLM에 CoT 분석 요청 중 ({_model})...");

        try
        {
            // Disable auto function calling - phi3 doesn't support tool use well
            var executionSettings = new OpenAIPromptExecutionSettings
            {
                Temperature = 0.3,
                MaxTokens = 2048
            };
            var args = new KernelArguments(executionSettings);
            var result = await _kernel.InvokePromptAsync(prompt, args);
            var responseText = result.GetValue<string>() ?? "";

            // Parse the structured response
            var signal = ParseSignal(responseText);

            // Emit full reasoning to UI
            if (!string.IsNullOrWhiteSpace(signal.Reasoning))
            {
                OnReasoning?.Invoke(signal.Reasoning);
            }
            OnLog?.Invoke($"SLM 판단: {signal.SignalDisplay} ({signal.Confidence}%)");

            // Track in history for next cycle
            RecordHistory(signal, indicators.CurrentPrice);

            return signal;
        }
        catch (Exception ex)
        {
            var innerMsg = ex.InnerException?.Message;
            var errorDetail = innerMsg != null ? $"{ex.Message} → {innerMsg}" : ex.Message;
            OnLog?.Invoke($"SLM 분석 실패: {errorDetail}");
            return new TradingSignal
            {
                Signal = SignalType.Wait,
                Reason = $"SLM 오류: {errorDetail}",
                Confidence = 0
            };
        }
    }

    private string BuildChainOfThoughtPrompt(TechnicalIndicatorResult ind, MarketSentiment? sentiment)
    {
        var sb = new StringBuilder();

        sb.AppendLine("당신은 업비트 거래소(BTC/KRW)의 전문 비트코인 트레이더입니다.");
        sb.AppendLine("아래 데이터를 단계별로 분석한 후 매매 판단을 내리세요.");
        sb.AppendLine("**반드시 한국어로 분석하고 답변하세요.** 기술 용어(RSI, MACD, MA 등)는 영어 그대로 사용해도 됩니다.");
        sb.AppendLine();

        // Section 1: 시장 데이터
        sb.AppendLine("## 현재 시장 데이터");
        sb.AppendLine($"- 현재가: {ind.CurrentPrice:N0} KRW");
        sb.AppendLine($"- 24시간 변동률: {ind.ChangeRate:P2}");
        sb.AppendLine($"- 24시간 거래량: {ind.Volume24h:N4} BTC");
        sb.AppendLine();

        // Section 2: 기술적 지표
        sb.AppendLine("## 기술적 지표");
        sb.AppendLine($"- RSI(14): {ind.Rsi:F2} ({ind.RsiStatus})");
        sb.AppendLine($"- MACD 라인: {ind.MacdLine:F2} / 시그널: {ind.SignalLine:F2} / 히스토그램: {ind.MacdHistogram:F2} ({ind.MacdStatus})");
        sb.AppendLine($"- MA5: {ind.Ma5:N0} / MA20: {ind.Ma20:N0} / MA60: {ind.Ma60:N0}");
        sb.AppendLine($"- 이동평균 추세: {ind.MaTrend}");
        sb.AppendLine($"- 현재가 vs MA20: {(ind.CurrentPrice > ind.Ma20 ? "상위" : "하위")} ({(ind.Ma20 > 0 ? ((ind.CurrentPrice - ind.Ma20) / ind.Ma20 * 100):0):+0.00;-0.00;0.00}%)");
        sb.AppendLine();

        // Section 3: 시장 심리
        if (sentiment != null)
        {
            sb.AppendLine("## 시장 심리");
            sb.AppendLine($"- 공포/탐욕 지수: {sentiment.FearGreedSummary}");
            if (sentiment.NewsHeadlines.Count > 0)
            {
                sb.AppendLine("- 최근 뉴스:");
                foreach (var headline in sentiment.NewsHeadlines.Take(5))
                {
                    sb.AppendLine($"  * {headline}");
                }
            }
            sb.AppendLine();
        }

        // Section 4: 이전 분석 이력
        if (_history.Count > 0)
        {
            sb.AppendLine("## 이전 분석 이력");
            foreach (var h in _history.TakeLast(5))
            {
                sb.AppendLine($"- [{h.Timestamp:HH:mm}] {h.Signal} 추천 (신뢰도: {h.Confidence}%), 당시 가격: {h.PriceAtAnalysis:N0} KRW");
                if (h.PriceChangeAfter != 0)
                    sb.AppendLine($"  이후 가격 변동: {h.PriceChangeAfter:+0.00;-0.00}%");
            }
            sb.AppendLine("이전 전략을 유지할지 수정할지 고려하세요.");
            sb.AppendLine();
        }

        // Section 5: 분석 지침
        sb.AppendLine("## 분석 지침");
        sb.AppendLine("다음 단계를 순서대로 수행하세요:");
        sb.AppendLine("1. 시장 개요: 현재 가격 움직임과 거래량 상황을 요약하세요.");
        sb.AppendLine("2. 지표 교차 분석: RSI, MACD, 이동평균이 일관된 신호를 보내는지 확인하세요. 괴리가 있으면 기록하세요.");
        sb.AppendLine("3. 심리 평가: 공포/탐욕 지수와 뉴스 헤드라인을 해석하세요. 시장이 과열인지 공포인지 판단하세요.");
        sb.AppendLine("4. 위험 평가: 현 시점에서 매수 또는 매도의 위험은 무엇인지, MA 수준의 지지/저항을 고려하세요.");
        sb.AppendLine("5. 최종 판단: 위의 모든 분석을 종합하여 최종 결정을 내리세요.");
        sb.AppendLine();

        // Section 6: 출력 형식
        sb.AppendLine("## 필수 출력 형식 (정확히 따르세요):");
        sb.AppendLine("REASONING: [위 5단계를 모두 다루는 단계별 분석을 한국어로 작성하세요]");
        sb.AppendLine("SIGNAL: [BUY 또는 SELL 또는 WAIT]");
        sb.AppendLine("CONFIDENCE: [0-100]");
        sb.AppendLine("REASON: [사용자를 위한 간결한 한 문장 요약을 한국어로 작성하세요]");

        return sb.ToString();
    }

    private static TradingSignal ParseSignal(string response)
    {
        var signal = new TradingSignal { Timestamp = DateTime.Now };

        // Extract REASONING block (everything between REASONING: and SIGNAL:)
        var reasoningStart = response.IndexOf("REASONING:", StringComparison.OrdinalIgnoreCase);
        var signalStart = response.IndexOf("SIGNAL:", StringComparison.OrdinalIgnoreCase);

        if (reasoningStart >= 0 && signalStart > reasoningStart)
        {
            signal.Reasoning = response[(reasoningStart + "REASONING:".Length)..signalStart].Trim();
        }
        else if (reasoningStart >= 0)
        {
            // REASONING exists but SIGNAL not found after it - take everything after REASONING:
            signal.Reasoning = response[(reasoningStart + "REASONING:".Length)..].Trim();
        }

        // Parse structured fields
        var lines = response.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        foreach (var line in lines)
        {
            var trimmed = line.Trim();
            if (trimmed.StartsWith("SIGNAL:", StringComparison.OrdinalIgnoreCase))
            {
                var value = trimmed["SIGNAL:".Length..].Trim().ToUpper();
                signal.Signal = value switch
                {
                    "BUY" => SignalType.Buy,
                    "SELL" => SignalType.Sell,
                    _ => SignalType.Wait
                };
            }
            else if (trimmed.StartsWith("CONFIDENCE:", StringComparison.OrdinalIgnoreCase))
            {
                var value = trimmed["CONFIDENCE:".Length..].Trim().TrimEnd('%');
                if (int.TryParse(value, out var conf))
                    signal.Confidence = Math.Clamp(conf, 0, 100);
            }
            else if (trimmed.StartsWith("REASON:", StringComparison.OrdinalIgnoreCase))
            {
                signal.Reason = trimmed["REASON:".Length..].Trim();
            }
        }

        if (string.IsNullOrEmpty(signal.Reason))
            signal.Reason = signal.Reasoning.Length > 100
                ? signal.Reasoning[..100] + "..."
                : (signal.Reasoning.Length > 0 ? signal.Reasoning : response.Trim());

        return signal;
    }

    private void RecordHistory(TradingSignal signal, decimal priceAtAnalysis)
    {
        // Update price change for the most recent history entry
        if (_history.Count > 0 && priceAtAnalysis > 0)
        {
            var last = _history[^1];
            if (last.PriceAtAnalysis > 0)
            {
                last.PriceChangeAfter = (priceAtAnalysis - last.PriceAtAnalysis) / last.PriceAtAnalysis * 100m;
            }
        }

        _history.Add(new AnalysisHistory
        {
            Timestamp = signal.Timestamp,
            Signal = signal.Signal,
            Confidence = signal.Confidence,
            Reason = signal.Reason,
            Reasoning = signal.Reasoning,
            PriceAtAnalysis = priceAtAnalysis
        });

        while (_history.Count > MaxHistoryCount)
            _history.RemoveAt(0);
    }

    public async Task<bool> TestConnectionAsync()
    {
        try
        {
            using var httpClient = new HttpClient { Timeout = TimeSpan.FromSeconds(5) };
            var response = await httpClient.GetAsync($"{_endpoint}/api/tags");
            return response.IsSuccessStatusCode;
        }
        catch
        {
            return false;
        }
    }
}

/// <summary>
/// Semantic Kernel plugin providing trading analysis tools that the SLM can call.
/// </summary>
public class TradingAnalysisPlugin
{
    [KernelFunction("get_volatility_assessment")]
    [Description("가격 변동률을 기반으로 시장 변동성을 평가합니다")]
    public string GetVolatilityAssessment(
        [Description("24시간 가격 변동률 (소수점, 예: 5%는 0.05)")] double changeRate)
    {
        var absChange = Math.Abs(changeRate * 100);
        return absChange switch
        {
            > 10 => $"극심한 변동성 ({absChange:F1}% 변동). 고위험 환경 - 포지션 축소를 권장합니다.",
            > 5 => $"높은 변동성 ({absChange:F1}% 변동). 진입 시 주의가 필요합니다.",
            > 2 => $"보통 변동성 ({absChange:F1}% 변동). 정상적인 거래 환경입니다.",
            _ => $"낮은 변동성 ({absChange:F1}% 변동). 시장이 안정적이며, 돌파 가능성이 있습니다."
        };
    }

    [KernelFunction("evaluate_rsi_macd_divergence")]
    [Description("RSI와 MACD 신호의 수렴/괴리 여부를 확인합니다")]
    public string EvaluateRsiMacdDivergence(
        [Description("RSI 값 (0-100)")] double rsi,
        [Description("MACD 히스토그램 값")] double macdHistogram)
    {
        bool rsiBullish = rsi < 50;
        bool macdBullish = macdHistogram > 0;

        if (rsiBullish && macdBullish)
            return "수렴 상승: RSI와 MACD 모두 상승 모멘텀을 시사합니다. 강한 매수 신호입니다.";
        if (!rsiBullish && !macdBullish)
            return "수렴 하락: RSI와 MACD 모두 하락 모멘텀을 시사합니다. 강한 매도 신호입니다.";
        if (rsiBullish && !macdBullish)
            return "괴리: RSI는 상승 여력이 있지만 MACD는 약세입니다. 혼합 신호 - 확인을 기다리세요.";
        return "괴리: RSI는 높지만 MACD가 강세로 전환 중입니다. 추세 반전 가능성이 있습니다.";
    }

    [KernelFunction("calculate_risk_reward")]
    [Description("지지선과 저항선을 기반으로 대략적인 손익비를 계산합니다")]
    public string CalculateRiskReward(
        [Description("현재 가격")] double currentPrice,
        [Description("가장 가까운 지지선 (MA20 또는 MA60)")] double supportLevel,
        [Description("최근 고점 또는 저항선")] double resistanceLevel)
    {
        if (supportLevel <= 0 || resistanceLevel <= 0 || currentPrice <= 0)
            return "계산 불가 - 유효하지 않은 가격 수준입니다.";

        var risk = currentPrice - supportLevel;
        var reward = resistanceLevel - currentPrice;

        if (risk <= 0) return "가격이 지지선 이하입니다. 지지선이 유지되면 위험이 최소화됩니다.";
        if (reward <= 0) return "가격이 저항선 이상입니다. 상승 여력이 제한적입니다.";

        var ratio = reward / risk;
        return ratio switch
        {
            > 3 => $"우수한 손익비 ({ratio:F1}:1). 유리한 진입 시점입니다.",
            > 2 => $"양호한 손익비 ({ratio:F1}:1). 거래 가능한 수준입니다.",
            > 1 => $"보통 손익비 ({ratio:F1}:1). 신중하게 접근하세요.",
            _ => $"불리한 손익비 ({ratio:F1}:1). 위험이 잠재적 보상을 초과합니다."
        };
    }
}
