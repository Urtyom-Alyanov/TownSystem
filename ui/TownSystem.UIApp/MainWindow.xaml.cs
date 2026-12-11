using System.Windows;

namespace TownSystem.UIApp;

/// <summary>
/// Главное окно приложения TownSystem.
/// </summary>
public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        Closed += (_, _) => (DataContext as IDisposable)?.Dispose();
    }
}