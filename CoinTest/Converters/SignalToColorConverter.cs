using System.Globalization;
using System.Windows.Data;
using System.Windows.Media;

namespace CoinTest.Converters;

public class SignalToColorConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        var signal = value?.ToString() ?? "";
        return signal switch
        {
            "매수" => new SolidColorBrush(Color.FromRgb(166, 227, 161)),   // Green
            "매도" => new SolidColorBrush(Color.FromRgb(243, 139, 168)),  // Red
            _ => new SolidColorBrush(Color.FromRgb(249, 226, 175))       // Yellow (대기)
        };
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}

public class ChangeRateToColorConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is decimal rate)
        {
            return rate switch
            {
                > 0 => new SolidColorBrush(Color.FromRgb(166, 227, 161)),  // Green
                < 0 => new SolidColorBrush(Color.FromRgb(243, 139, 168)), // Red
                _ => new SolidColorBrush(Color.FromRgb(205, 214, 244))    // Neutral
            };
        }
        return new SolidColorBrush(Color.FromRgb(205, 214, 244));
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}

public class BoolToConnectionTextConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        return value is true ? "연결됨" : "연결 끊김";
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}

public class RsiToColorConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is decimal rsi)
        {
            return rsi switch
            {
                > 70 => new SolidColorBrush(Color.FromRgb(243, 139, 168)),  // Overbought - Red
                < 30 => new SolidColorBrush(Color.FromRgb(166, 227, 161)),  // Oversold - Green
                _ => new SolidColorBrush(Color.FromRgb(249, 226, 175))      // Neutral - Yellow
            };
        }
        return new SolidColorBrush(Color.FromRgb(205, 214, 244));
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}
