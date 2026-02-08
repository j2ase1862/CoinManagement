using CoinTest.Models;
using LiteDB;

namespace CoinTest.Services;

public class DataStorageService : IDisposable
{
    private readonly LiteDatabase _db;
    private readonly ILiteCollection<TradeRecord> _trades;
    private bool _disposed;

    public DataStorageService(string dbPath = "CoinTest.db")
    {
        _db = new LiteDatabase(dbPath);
        _trades = _db.GetCollection<TradeRecord>("trades");
        _trades.EnsureIndex(x => x.Timestamp);
    }

    public void SaveTrade(TradeRecord trade)
    {
        _trades.Insert(trade);
    }

    public List<TradeRecord> GetRecentTrades(int count = 50)
    {
        return _trades.Query()
            .OrderByDescending(x => x.Timestamp)
            .Limit(count)
            .ToList();
    }

    public List<TradeRecord> GetTradesByDateRange(DateTime from, DateTime to)
    {
        return _trades.Query()
            .Where(x => x.Timestamp >= from && x.Timestamp <= to)
            .OrderByDescending(x => x.Timestamp)
            .ToList();
    }

    public decimal GetTotalProfitLoss()
    {
        var trades = _trades.FindAll().ToList();
        var buys = trades.Where(t => t.Side == "bid").Sum(t => t.Amount);
        var sells = trades.Where(t => t.Side == "ask").Sum(t => t.Amount);
        return sells - buys;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _db.Dispose();
        GC.SuppressFinalize(this);
    }
}
