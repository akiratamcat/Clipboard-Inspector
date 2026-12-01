using Avalonia.Controls;
using Avalonia.Interactivity;

namespace ClipboardInspector.App.Views;

/// <summary>The About dialog (FR-18). Its DataContext is an <see cref="Services.AboutInfo"/>.</summary>
public sealed partial class AboutWindow : Window
{
    /// <summary>Initializes a new instance of the <see cref="AboutWindow"/> class.</summary>
    public AboutWindow()
    {
        InitializeComponent();
    }

    private void OnCloseClick(object? sender, RoutedEventArgs e) => Close();
}
