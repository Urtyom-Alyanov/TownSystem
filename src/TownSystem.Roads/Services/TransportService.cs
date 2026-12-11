using TownSystem.Roads.Models;
using TownSystem.SharedLib.Contracts;
using TownSystem.SharedLib.Core;

namespace TownSystem.Roads.Services;

/// <summary>
/// Управляет базовыми транспортными средствами и их движением по дорожной сети.
/// </summary>
public sealed class TransportService
{
    private readonly RoadNetwork _roadNetwork;
    private readonly Dictionary<EntityId, Vehicle> _vehicles = [];

    public TransportService(RoadNetwork roadNetwork)
    {
        _roadNetwork = roadNetwork ?? throw new ArgumentNullException(nameof(roadNetwork));
    }

    public IReadOnlyCollection<Vehicle> Vehicles => _vehicles.Values;

    public int VehicleCount => _vehicles.Count;

    public int ActiveVehicleCount => _vehicles.Values.Count(v => v.Status == VehicleStatus.Moving);

    /// <summary>
    /// Создаёт транспортное средство и регистрирует его в системе.
    /// </summary>
    public Vehicle SpawnVehicle(string name, TransportMode mode, Position position, double? baseSpeed = null)
    {
        Vehicle vehicle = new(name, mode, position, baseSpeed);
        _vehicles[vehicle.Id] = vehicle;
        return vehicle;
    }

    /// <summary>
    /// Возвращает транспорт по идентификатору или null.
    /// </summary>
    public Vehicle? GetVehicle(EntityId id) => _vehicles.GetValueOrDefault(id);

    /// <summary>
    /// Удаляет транспортное средство.
    /// </summary>
    public bool RemoveVehicle(EntityId id) => _vehicles.Remove(id);

    /// <summary>
    /// Строит маршрут от текущей позиции транспорта до пункта назначения и запускает движение.
    /// </summary>
    public bool TryDispatch(EntityId vehicleId, Position destination)
    {
        if (!_vehicles.TryGetValue(vehicleId, out Vehicle? vehicle))
        {
            return false;
        }

        Route? route = _roadNetwork.FindRoute(vehicle.Position, destination, vehicle.Mode);
        if (route is null)
        {
            return false;
        }

        vehicle.AssignRoute(route);
        return true;
    }

    /// <summary>
    /// Обновляет положение всех транспортных средств за такт симуляции.
    /// </summary>
    public void UpdateAll(TimeSpan delta)
    {
        if (delta <= TimeSpan.Zero)
        {
            return;
        }

        foreach (Vehicle vehicle in _vehicles.Values)
        {
            if (vehicle.Status is not (VehicleStatus.Moving or VehicleStatus.Blocked))
            {
                continue;
            }

            if (IsPathBlocked(vehicle))
            {
                vehicle.MarkBlocked();
                continue;
            }

            vehicle.ResumeIfBlocked();

            double multiplier = GetCurrentSpeedMultiplier(vehicle);
            vehicle.Update(delta, multiplier);
        }
    }

    internal void Clear() => _vehicles.Clear();

    internal void AddRestoredVehicle(Vehicle vehicle) => _vehicles[vehicle.Id] = vehicle;

    private bool IsPathBlocked(Vehicle vehicle)
    {
        if (vehicle.Mode is TransportMode.Air or TransportMode.Ship)
        {
            return false;
        }

        if (vehicle.CurrentRoute is null || vehicle.CurrentWaypointIndex >= vehicle.CurrentRoute.Points.Count)
        {
            return false;
        }

        Position nextPoint = vehicle.CurrentRoute.Points[vehicle.CurrentWaypointIndex];
        if (!nextPoint.TryToCell(out uint x, out uint y))
        {
            return true;
        }

        RoadCell? road = _roadNetwork.GetRoad(x, y);
        return road is null || road.IsBlocked || !RoadTypeInfo.Supports(road.Type, vehicle.Mode);
    }

    private double GetCurrentSpeedMultiplier(Vehicle vehicle)
    {
        if (vehicle.Mode is TransportMode.Air or TransportMode.Ship)
        {
            return 1.0;
        }

        if (vehicle.Position.TryToCell(out uint x, out uint y))
        {
            RoadCell? road = _roadNetwork.GetRoad(x, y);
            if (road is not null)
            {
                return road.SpeedMultiplier;
            }
        }

        return 1.0;
    }
}