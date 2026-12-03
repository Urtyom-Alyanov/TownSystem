
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;

using TownSystem.FireService.Development;
using TownSystem.FireService.Events;
using TownSystem.FireService.Modules;
using TownSystem.FireService.Services;
using TownSystem.FireService.Models;

using TownSystem.Map.Services;
using TownSystem.Map.UI.ViewModels;

using TownSystem.SharedLib.Contracts;
using TownSystem.SharedLib.Emergencies;
using TownSystem.SharedLib.Events;
using TownSystem.SharedLib.Simulation;

using TownSystem.Map.UI.Views;

namespace TownSystem.Map.UI;

public partial class MainWindow : Window
{
    private readonly World _world;
    private readonly MapModule _mapModule;
    private readonly TownSystem.Map.Models.Map _map;
    private readonly IFireServiceManagementService _fireService;
    private readonly IEmergencyManagementService _emergencies;
    private readonly FireServicePanel FireServiceControl;
    private readonly DispatcherTimer _simulationTimer;
    private readonly IDisposable _fireSubscription;
    private readonly IDisposable _emergencyReportedSubscription;
    private readonly IDisposable _emergencyResolvedSubscription;
    private readonly IDisposable _emergencyCancelledSubscription;

    public MainWindow()
    {
        InitializeComponent();

        // Создаём карту, которая будет общей для мира и интерфейса.
        _map = new MapGenerator().Generate(1600, 800);

        _mapModule = new MapModule(_map);
        _world = new World();

        // Регистрируем модули в правильном порядке.
        _world.RegisterModule(_mapModule);
        _world.RegisterModule(new TemporaryBuildingRegistryModule());
        _world.RegisterModule(new EmergencyModule());
        _world.RegisterModule(new FireServiceModule());

        _world.Start();

        _fireService =
            _world.GetService<IFireServiceManagementService>();

        _emergencies =
            _world.GetService<IEmergencyManagementService>();

        // Карта отображает ту же модель, что и MapModule.
        CityMap.DataContext =
            new MapViewModel(_map)
            {
                CanGenerateMap = false
            };

        CityMap.CellSelected += OnMapCellSelected;

        // Панель получает сервисы именно этого мира.
        FireServiceControl = new FireServicePanel(
            _fireService,
            _emergencies,
            _map);

        FireServiceHost.Content = FireServiceControl;

        // Обновляем визуальные объекты после изменения состояния.
        _fireSubscription =
            _world.Events.Subscribe<FireServiceStateChanged>(
                _ => Dispatcher.BeginInvoke(
                    new Action(RefreshWorldObjects)));

        _emergencyReportedSubscription =
            _world.Events.Subscribe<EmergencyReported>(
                _ => Dispatcher.BeginInvoke(
                    new Action(RefreshWorldObjects)));

        _emergencyResolvedSubscription =
            _world.Events.Subscribe<EmergencyResolved>(
                _ => Dispatcher.BeginInvoke(
                    new Action(RefreshWorldObjects)));

        _emergencyCancelledSubscription =
            _world.Events.Subscribe<EmergencyCancelled>(
                _ => Dispatcher.BeginInvoke(
                    new Action(RefreshWorldObjects)));

        // Симуляция обновляется в UI-потоке.
        _simulationTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(100)
        };

        _simulationTimer.Tick += (_, _) =>
        {
            _world.Update(TimeSpan.FromMilliseconds(100));
            FireServiceControl.RefreshData();
            RefreshWorldObjects();
        };

        _simulationTimer.Start();

        Closed += OnClosed;

        RefreshWorldObjects();
    }
    private void FireServiceToggle_Click(
        object sender,
        RoutedEventArgs e)
    {
        FireServicePanel.Visibility =
            FireServicePanel.Visibility == Visibility.Visible
                ? Visibility.Collapsed
                : Visibility.Visible;

        FireServiceControl.RefreshData();
    }

    private void OnMapCellSelected(int x, int y)
    {
        FireServiceControl.SetSelectedCell(x, y);
    }

    private void RefreshWorldObjects()
    {
        CityMap.ObjectLayer.Children.Clear();

        foreach (FireStation station in _fireService.Stations)
        {
            var marker = new Border
            {
                Width = MapView.CellSize,
                Height = MapView.CellSize,
                Background = new SolidColorBrush(
                    Color.FromArgb(230, 35, 65, 75)),
                BorderBrush = Brushes.White,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Child = new TextBlock
                {
                    Text = "🚒",
                    FontSize = MapView.CellSize * 0.65,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                    TextAlignment = TextAlignment.Center,
                    ToolTip = station.Name
                }
            };

            Canvas.SetLeft(
                marker,
                station.Position.X * MapView.CellSize);

            Canvas.SetTop(
                marker,
                station.Position.Y * MapView.CellSize);

            CityMap.ObjectLayer.Children.Add(marker);
        }

        foreach (EmergencyIncident incident in _emergencies.Incidents
                     .Where(item =>
                         item.Status is EmergencyStatus.Reported
                             or EmergencyStatus.InProgress))
        {
            var marker = new Border
            {
                Width = 32,
                Height = 32,
                Background = Brushes.DarkRed,
                CornerRadius = new CornerRadius(16),
                Child = new TextBlock
                {
                    Text = "🔥",
                    FontSize = 19,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                    ToolTip = $"{incident.Name}, тяжесть {incident.Severity}"
                }
            };

            Canvas.SetLeft(
                marker,
                incident.Location.X * MapView.CellSize);

            Canvas.SetTop(
                marker,
                incident.Location.Y * MapView.CellSize);

            CityMap.ObjectLayer.Children.Add(marker);
        }
    }

    private void OnClosed(object? sender, EventArgs e)
    {
        _simulationTimer.Stop();

        _fireSubscription.Dispose();
        _emergencyReportedSubscription.Dispose();
        _emergencyResolvedSubscription.Dispose();
        _emergencyCancelledSubscription.Dispose();
    }
}
