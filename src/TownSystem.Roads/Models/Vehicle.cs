using TownSystem.SharedLib.Contracts;
using TownSystem.SharedLib.Core;

namespace TownSystem.Roads.Models;

/// <summary>
/// Состояние транспортного средства.
/// </summary>
public enum VehicleStatus
{
    Idle,
    Moving,
    Arrived,
    Blocked
}

/// <summary>
/// Базовая модель транспортного средства, перемещающегося по маршруту.
/// </summary>
public sealed class Vehicle : EntityBase
{
    private const double ArrivalEpsilon = 1e-6;

    public Vehicle(string name, TransportMode mode, Position position, double? baseSpeed = null, EntityId? id = null)
        : base(ValidateName(name), id)
    {
        double speed = baseSpeed ?? RoadTypeInfo.GetDefaultVehicleSpeed(mode);
        if (speed <= 0 || double.IsNaN(speed) || double.IsInfinity(speed))
        {
            throw new ArgumentOutOfRangeException(nameof(baseSpeed), "Скорость должна быть положительным числом.");
        }

        Mode = mode;
        Position = position;
        BaseSpeed = speed;
        Status = VehicleStatus.Idle;
    }

    public TransportMode Mode { get; }

    public Position Position { get; private set; }

    /// <summary>
    /// Базовая скорость в клетках за игровой час.
    /// </summary>
    public double BaseSpeed { get; }

    public VehicleStatus Status { get; private set; }

    public Route? CurrentRoute { get; private set; }

    public int CurrentWaypointIndex { get; private set; }

    public double DistanceTraveled { get; private set; }

    public Position? Destination => CurrentRoute is { Points.Count: > 0 }
        ? CurrentRoute.Points[^1]
        : null;

    /// <summary>
    /// Назначает маршрут и переводит транспорт в движение.
    /// </summary>
    public void AssignRoute(Route route)
    {
        ArgumentNullException.ThrowIfNull(route);
        if (route.Points.Count == 0)
        {
            throw new ArgumentException("Маршрут должен содержать хотя бы одну точку.", nameof(route));
        }

        CurrentRoute = route;
        if (route.Points.Count == 1)
        {
            Position = route.Points[0];
            CurrentWaypointIndex = 0;
            Status = VehicleStatus.Arrived;
            return;
        }

        CurrentWaypointIndex = 1;
        Status = VehicleStatus.Moving;
    }

    /// <summary>
    /// Останавливает транспорт и сбрасывает текущий маршрут.
    /// </summary>
    public void Stop()
    {
        CurrentRoute = null;
        CurrentWaypointIndex = 0;
        Status = VehicleStatus.Idle;
    }

    /// <summary>
    /// Помечает транспорт как заблокированный (например, при перекрытии дороги).
    /// </summary>
    public void MarkBlocked()
    {
        if (Status == VehicleStatus.Moving)
        {
            Status = VehicleStatus.Blocked;
        }
    }

    /// <summary>
    /// Возобновляет движение заблокированного транспорта, если путь освободился.
    /// </summary>
    public void ResumeIfBlocked()
    {
        if (Status == VehicleStatus.Blocked && CurrentRoute is not null)
        {
            Status = VehicleStatus.Moving;
        }
    }

    /// <summary>
    /// Продвигает транспорт вдоль назначенного маршрута за интервал игрового времени.
    /// </summary>
    public void Update(TimeSpan delta, double speedMultiplier = 1.0)
    {
        if (Status != VehicleStatus.Moving || CurrentRoute is null || delta <= TimeSpan.Zero)
        {
            return;
        }

        double effectiveSpeed = BaseSpeed * Math.Max(0.1, speedMultiplier);
        double remainingDistance = effectiveSpeed * delta.TotalHours;

        while (remainingDistance > ArrivalEpsilon && CurrentWaypointIndex < CurrentRoute.Points.Count)
        {
            Position target = CurrentRoute.Points[CurrentWaypointIndex];
            double distanceToTarget = Position.DistanceTo(target);

            if (distanceToTarget <= remainingDistance + ArrivalEpsilon)
            {
                Position = target;
                DistanceTraveled += distanceToTarget;
                remainingDistance -= distanceToTarget;
                CurrentWaypointIndex++;
            }
            else
            {
                double ratio = remainingDistance / distanceToTarget;
                double nextX = Position.X + ((target.X - Position.X) * ratio);
                double nextY = Position.Y + ((target.Y - Position.Y) * ratio);
                Position = new Position(nextX, nextY);
                DistanceTraveled += remainingDistance;
                remainingDistance = 0;
            }
        }

        if (CurrentWaypointIndex >= CurrentRoute.Points.Count)
        {
            Status = VehicleStatus.Arrived;
        }
    }

    internal void RestoreState(
        VehicleStatus status,
        Route? route,
        int waypointIndex,
        double distanceTraveled)
    {
        Status = status;
        CurrentRoute = route;
        CurrentWaypointIndex = route is null ? 0 : Math.Clamp(waypointIndex, 0, route.Points.Count);
        DistanceTraveled = Math.Max(0, distanceTraveled);
    }

    private static string ValidateName(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("Имя транспорта не может быть пустым.", nameof(name));
        }

        return name.Trim();
    }
}