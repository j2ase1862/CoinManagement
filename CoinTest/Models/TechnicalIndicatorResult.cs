namespace CoinTest.Models;

public class TechnicalIndicatorResult
{
    public decimal Rsi { get; set; }
    public decimal MacdLine { get; set; }
    public decimal SignalLine { get; set; }
    public decimal MacdHistogram { get; set; }
    public decimal Ma5 { get; set; }
    public decimal Ma20 { get; set; }
    public decimal Ma60 { get; set; }
    public decimal CurrentPrice { get; set; }
    public decimal Volume24h { get; set; }
    public decimal ChangeRate { get; set; }

    public string RsiStatus => Rsi switch
    {
        > 70 => "과매수",
        < 30 => "과매도",
        _ => "중립"
    };

    public string MacdStatus => MacdHistogram switch
    {
        > 0 => "상승",
        < 0 => "하락",
        _ => "중립"
    };

    public string MaTrend
    {
        get
        {
            if (Ma5 > Ma20 && Ma20 > Ma60) return "강한 상승추세";
            if (Ma5 < Ma20 && Ma20 < Ma60) return "강한 하락추세";
            if (Ma5 > Ma20) return "단기 상승추세";
            if (Ma5 < Ma20) return "단기 하락추세";
            return "횡보";
        }
    }
}
