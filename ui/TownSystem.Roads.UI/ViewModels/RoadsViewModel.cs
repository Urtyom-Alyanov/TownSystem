using System.Windows.Input;

using TownSystem.Roads.Models;
using TownSystem.Roads.Services;
using TownSystem.SharedLib.Contracts;
using TownSystem.SharedLib.Core;
using TownSystem.SharedLib.Simulation;
using TownSystem.UILib.Mvvm;

namespace TownSystem.Roads.UI.ViewModels;

public sealed class RoadsViewModel : ModuleViewModel
{
    private readonly RoadNetwork _roadNetwork;
    private readonly TransportService _transport;

    private int _roadCount;
    private int _vehicleCount;
    private int _activeVehicleCount;
    private string _startX = "0";
    private string _startY = "0";
    private string _endX = "10";
    private string _endY = "0";
    private RoadType _selectedRoadType = RoadType.AsphaltRoad;

    private string _vehicleName = "Автомобиль №1";
    private TransportMode _selectedTransportMode = TransportMode.Car;
    private string _destX = "10";
    private string _destY = "0";
    private string _statusMessage = "Готово";

    public RoadsViewModel(IWorld world) : base(world, "Дороги и транспорт")
    {
        _roadNetwork = world.GetService<RoadNetwork>();
        _transport = world.GetService<TransportService>();

        BuildLineCommand = new RelayCommand(BuildLine);
        RemoveRoadCommand = new RelayCommand(RemoveRoad);
        FindRouteCommand = new RelayCommand(CheckRoute);
        SpawnVehicleCommand = new RelayCommand(SpawnVehicle);
        DispatchSelectedCommand = new RelayCommand(DispatchSelected, () => Vehicles.SelectedItem is not null);
        StopSelectedCommand = new RelayCommand(StopSelected, () => Vehicles.SelectedItem is not null);
        RemoveSelectedCommand = new RelayCommand(RemoveSelected, () => Vehicles.SelectedItem is not null);

        Refresh();
    }

    public EntityListViewModel<Vehicle> Vehicles { get; } = new();

    public IReadOnlyList<RoadType> RoadTypes { get; } = Enum.GetValues<RoadType>();

    public IReadOnlyList<TransportMode> TransportModes { get; } = Enum.GetValues<TransportMode>();

    public int RoadCount { get => _roadCount; private set => SetProperty(ref _roadCount, value); }

    public int VehicleCount { get => _vehicleCount; private set => SetProperty(ref _vehicleCount, value); }

    public int ActiveVehicleCount { get => _activeVehicleCount; private set => SetProperty(ref _activeVehicleCount, value); }

    public string StartX { get => _startX; set => SetProperty(ref _startX, value); }

    public string StartY { get => _startY; set => SetProperty(ref _startY, value); }

    public string EndX { get => _endX; set => SetProperty(ref _endX, value); }

    public string EndY { get => _endY; set => SetProperty(ref _endY, value); }

    public RoadType SelectedRoadType { get => _selectedRoadType; set => SetProperty(ref _selectedRoadType, value); }

    public string VehicleName { get => _vehicleName; set => SetProperty(ref _vehicleName, value); }

    public TransportMode SelectedTransportMode { get => _selectedTransportMode; set => SetProperty(ref _selectedTransportMode, value); }

    public string DestX { get => _destX; set => SetProperty(ref _destX, value); }

    public string DestY { get => _destY; set => SetProperty(ref _destY, value); }

    public string StatusMessage { get => _statusMessage; private set => SetProperty(ref _statusMessage, value); }

    public ICommand BuildLineCommand { get; }

    public ICommand RemoveRoadCommand { get; }

    public ICommand FindRouteCommand { get; }

    public ICommand SpawnVehicleCommand { get; }

    public ICommand DispatchSelectedCommand { get; }

    public ICommand StopSelectedCommand { get; }

    public ICommand RemoveSelectedCommand { get; }

    public override void Refresh()
    {
        RoadCount = _roadNetwork.RoadCount;
        VehicleCount = _transport.VehicleCount;
        ActiveVehicleCount = _transport.ActiveVehicleCount;
        Vehicles.Load(_transport.Vehicles);
    }

    private void BuildLine()
    {
        if (!uint.TryParse(StartX, out uint x1) || !uint.TryParse(StartY, out uint y1)
            || !uint.TryParse(EndX, out uint x2) || !uint.TryParse(EndY, out uint y2))
        {
            StatusMessage = "Укажите корректные неотрицательные координаты дороги.";
            return;
        }

        int built = _roadNetwork.BuildLine(x1, y1, x2, y2, SelectedRoadType);
        StatusMessage = $"Построено/обновлено клеток дороги: {built} ({SelectedRoadType}).";
        Refresh();
    }

    private void RemoveRoad()
    {
        if (!uint.TryParse(StartX, out uint x) || !uint.TryParse(StartY, out uint y))
        {
            StatusMessage = "Укажите корректные координаты X и Y для удаления.";
            return;
        }

        bool removed = _roadNetwork.RemoveRoad(x, y);
        StatusMessage = removed ? $"Дорога в клетке ({x}; {y}) удалена." : $"В клетке ({x}; {y}) нет дороги.";
        Refresh();
    }

    private void CheckRoute()
    {
        if (!uint.TryParse(StartX, out uint x1) || !uint.TryParse(StartY, out uint y1)
            || !uint.TryParse(EndX, out uint x2) || !uint.TryParse(EndY, out uint y2))
        {
            StatusMessage = "Укажите корректные координаты для построения маршрута.";
            return;
        }

        Route? route = _roadNetwork.FindRoute(Position.FromCell(x1, y1), Position.FromCell(x2, y2), SelectedTransportMode);
        StatusMessage = route is null
            ? $"Маршрут ({SelectedTransportMode}) от ({x1}; {y1}) до ({x2}; {y2}) не найден."
            : $"Маршрут найден: {route.Points.Count} точек, длина {route.Length:F1} кл.";
    }

    private void SpawnVehicle()
    {
        if (!uint.TryParse(StartX, out uint x) || !uint.TryParse(StartY, out uint y))
        {
            StatusMessage = "Укажите корректные стартовые координаты транспорта.";
            return;
        }

        string name = string.IsNullOrWhiteSpace(VehicleName)
            ? $"{SelectedTransportMode} #{_transport.VehicleCount + 1}"
            : VehicleName.Trim();

        Vehicle vehicle = _transport.SpawnVehicle(name, SelectedTransportMode, new Position(x + 0.5, y + 0.5));
        StatusMessage = $"Создан транспорт «{vehicle.Name}» ({vehicle.Mode}) в ({x}; {y}).";
        Refresh();
        Vehicles.SelectedItem = vehicle;
    }

    private void DispatchSelected()
    {
        if (Vehicles.SelectedItem is not { } selected)
        {
            return;
        }

        if (!uint.TryParse(DestX, out uint x) || !uint.TryParse(DestY, out uint y))
        {
            StatusMessage = "Укажите корректные координаты пункта назначения.";
            return;
        }

        bool dispatched = _transport.TryDispatch(selected.Id, Position.FromCell(x, y));
        StatusMessage = dispatched
            ? $"«{selected.Name}» отправлен к ({x}; {y})."
            : $"Не удалось построить маршрут для «{selected.Name}» к ({x}; {y}).";
        Refresh();
    }

    private void StopSelected()
    {
        if (Vehicles.SelectedItem is not { } selected)
        {
            return;
        }

        selected.Stop();
        StatusMessage = $"«{selected.Name}» остановлен.";
        Refresh();
    }

    private void RemoveSelected()
    {
        if (Vehicles.SelectedItem is not { } selected)
        {
            return;
        }

        _transport.RemoveVehicle(selected.Id);
        StatusMessage = $"«{selected.Name}» удалён.";
        Refresh();
    }
}