using System.Collections.Specialized;
using System.Windows;
using CoinTest.ViewModels;

namespace CoinTest;

public partial class MainWindow : Window
{
    private readonly MainViewModel _viewModel;

    public MainWindow()
    {
        InitializeComponent();
        _viewModel = new MainViewModel();
        DataContext = _viewModel;

        // Auto-scroll log lists
        ((INotifyCollectionChanged)_viewModel.LogMessages).CollectionChanged += (_, _) =>
        {
            if (LogListBox.Items.Count > 0)
                LogListBox.ScrollIntoView(LogListBox.Items[^1]);
        };

        ((INotifyCollectionChanged)_viewModel.SlmMessages).CollectionChanged += (_, _) =>
        {
            if (SlmListBox.Items.Count > 0)
                SlmListBox.ScrollIntoView(SlmListBox.Items[^1]);
        };
    }

    private void SecretKeyBox_PasswordChanged(object sender, RoutedEventArgs e)
    {
        _viewModel.SecretKey = SecretKeyBox.Password;
    }

    private void Window_Closing(object sender, System.ComponentModel.CancelEventArgs e)
    {
        _viewModel.Dispose();
    }
}
