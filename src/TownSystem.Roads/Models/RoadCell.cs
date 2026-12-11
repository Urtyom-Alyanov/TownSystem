using TownSystem.SharedLib.Core;

namespace TownSystem.Roads.Models;

/// <summary>
/// Клетка дорожной сети на карте города.
/// </summary>
public sealed class RoadCell
{
    public RoadCell(uint x, uint y, RoadType type, bool isBlocked = false)
    {
        X = x;
        Y = y;
        Type = type;
        IsBlocked = isBlocked;
    }

    public uint X { get; }

    public uint Y { get; }

    public RoadType Type { get; set; }

    /// <summary>
    /// Временное перекрытие участка (авария, ремонт).
    /// </summary>
    public bool IsBlocked { get; set; }

    /// <summary>
    /// Множитель скорости для этого типа дороги.
    /// </summary>
    public double SpeedMultiplier => RoadTypeInfo.GetSpeedMultiplier(Type);

    /// <summary>
    /// Центр клетки для построения маршрутов.
    /// </summary>
    public Position Center => new(X + 0.5, Y + 0.5);
}