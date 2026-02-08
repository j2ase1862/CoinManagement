using System.Windows;

namespace CoinTest;

public partial class App : Application
{
    private bool _errorShown;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        DispatcherUnhandledException += (_, args) =>
        {
            if (_errorShown) { args.Handled = true; return; }
            _errorShown = true;

            MessageBox.Show(
                $"예기치 않은 오류가 발생했습니다:\n\n{args.Exception.Message}\n\n{args.Exception.StackTrace}",
                "CoinTest 오류",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            args.Handled = true;
            _errorShown = false;
        };
    }
}
