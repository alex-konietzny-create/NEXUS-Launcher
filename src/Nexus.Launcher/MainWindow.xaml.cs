using System;
using System.IO;
using System.Linq;
using System.Reflection;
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

            var assembly = Assembly.GetExecutingAssembly();
            var html = ReadEmbeddedText(assembly, ".UI.index.html");
            var css = ReadEmbeddedText(assembly, ".UI.styles.css");
            var javascript = ReadEmbeddedText(assembly, ".UI.app.js");

            html = html.Replace(
                "<link rel=\"stylesheet\" href=\"styles.css\">",
                "<style>\n" + css + "\n</style>",
                StringComparison.Ordinal);
            html = html.Replace(
                "<script src=\"app.js\"></script>",
                "<script>\n" + javascript + "\n</script>",
                StringComparison.Ordinal);

            LauncherWebView.NavigateToString(html);
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                "NEXUS could not initialize its interface. Please install or repair the Microsoft Edge WebView2 Runtime.\n\n" + ex.Message,
                "NEXUS Launcher",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
    }

    private static string ReadEmbeddedText(Assembly assembly, string resourceSuffix)
    {
        var resourceName = assembly.GetManifestResourceNames()
            .SingleOrDefault(name => name.EndsWith(resourceSuffix, StringComparison.OrdinalIgnoreCase));

        if (resourceName is null)
            throw new InvalidOperationException("Embedded launcher resource not found: " + resourceSuffix);

        using var stream = assembly.GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException("Could not open embedded launcher resource: " + resourceName);
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
