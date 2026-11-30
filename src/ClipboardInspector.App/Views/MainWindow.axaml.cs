using Avalonia.Controls;
using Avalonia.Threading;
using ClipboardInspector.App.ViewModels;

namespace ClipboardInspector.App.Views;

/// <summary>The main window. Hosts the change monitor timer (design 7.1, ChangeMonitor).</summary>
public sealed partial class MainWindow : Window
{
    /// <summary>Polling interval of the change monitor (NFR-03: detection within 1 second).</summary>
    public static readonly TimeSpan ChangeMonitorInterval = TimeSpan.FromMilliseconds(300);

    private readonly DispatcherTimer _changeMonitor;
    private bool _checking;

    /// <summary>Initializes a new instance of the <see cref="MainWindow"/> class.</summary>
    public MainWindow()
    {
        InitializeComponent();
        _changeMonitor = new DispatcherTimer { Interval = ChangeMonitorInterval };
        _changeMonitor.Tick += OnChangeMonitorTick;
        Opened += OnOpened;
        Closed += (_, _) => _changeMonitor.Stop();
    }

    private MainWindowViewModel? ViewModel => DataContext as MainWindowViewModel;

    private async void OnOpened(object? sender, EventArgs e)
    {
        if (ViewModel is { } vm)
        {
            await vm.RefreshAsync();
        }

        _changeMonitor.Start();
    }

    private async void OnChangeMonitorTick(object? sender, EventArgs e)
    {
        if (_checking || ViewModel is not { } vm)
        {
            return;
        }

        _checking = true;
        try
        {
            await vm.CheckForChangesAsync();
        }
        finally
        {
            _checking = false;
        }
    }
}
