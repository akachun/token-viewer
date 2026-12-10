using System.Diagnostics;
using System.Windows;
using TokenViewer.Core.Providers;

namespace TokenViewer.App.Views;

public partial class GeminiAuthWindow : Window
{
    private readonly GeminiProvider _gemini;
    private bool _completed;

    public GeminiAuthWindow(GeminiProvider gemini)
    {
        InitializeComponent();
        _gemini = gemini;
        Closed += (_, _) => { if (!_completed) Cancelled?.Invoke(); };
    }

    public event Action? Completed;
    public event Action? Cancelled;

    private void OnConnect(object sender, RoutedEventArgs e)
    {
        _gemini.Enable();
        _completed = true;
        Close();
        Completed?.Invoke();
    }

    private void OnCancel(object sender, RoutedEventArgs e) => Close();
    private void OnOpenInstall(object sender, RoutedEventArgs e) => Open("https://antigravity.google/docs/cli-getting-started");
    private void OnOpenGuide(object sender, RoutedEventArgs e) => Open("https://github.com/akachun/token-viewer#antigravity-cli-연동");

    private static void Open(string url) => Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
}
