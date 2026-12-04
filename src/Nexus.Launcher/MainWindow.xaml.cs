using System;
using System.IO;
using System.Windows;

namespace Nexus.Launcher;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        Loaded += MainWindow_Loaded;
    }

    private async void MainWindow_Loaded(object sender, RoutedEventArgs e)
    {
        try
        {
            await LauncherWebView.EnsureCoreWebView2Async();
            var pagePath = Path.Combine(AppContext.BaseDirectory, "UI", "index.html");
            if (!File.Exists(pagePath))
            {
                MessageBox.Show($"The launcher interface could not be found:\n{pagePath}",
                    "NEXUS Launcher", MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }
            LauncherWebView.Source = new Uri(pagePath);
        }
        catch (Exception ex)
        {
            MessageBox.Show("WebView2 could not be initialized. Please install or repair the Microsoft Edge WebView2 Runtime.\n\n" + ex.Message,
                "NEXUS Launcher", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }
}
