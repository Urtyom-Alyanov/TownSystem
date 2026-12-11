using TownSystem.SharedLib.Contracts;

namespace TownSystem.Roads.Models;

/// <summary>
/// Тип дорожного покрытия / транспортного пути.
/// </summary>
public enum RoadType
{
    /// <summary>Пешеходная и велодорожка.</summary>
    Footpath,

    /// <summary>Грунтовая дорога.</summary>
    DirtRoad,

    /// <summary>Городская асфальтовая дорога.</summary>
    AsphaltRoad,

    /// <summary>Скоростная магистраль (только авто и автобусы).</summary>
    Highway,

    /// <summary>Мост (может проходить по воде и суше).</summary>
    Bridge,

    /// <summary>Железнодорожный путь.</summary>
    RailTrack
}

/// <summary>
/// Характеристики типов дорог: множитель скорости и допустимые виды транспорта.
/// </summary>
public static class RoadTypeInfo
{
    /// <summary>
    /// Множитель скорости движения по дороге (1.0 — стандартная асфальтовая дорога).
    /// </summary>
    public static double GetSpeedMultiplier(RoadType type) => type switch
    {
        RoadType.Footpath => 0.8,
        RoadType.DirtRoad => 0.65,
        RoadType.AsphaltRoad => 1.0,
        RoadType.Highway => 1.6,
        RoadType.Bridge => 0.9,
        RoadType.RailTrack => 1.8,
        _ => 1.0
    };

    /// <summary>
    /// Проверяет, разрешён ли указанный способ передвижения на этом типе дороги.
    /// </summary>
    public static bool Supports(RoadType type, TransportMode mode) => type switch
    {
        RoadType.Footpath => mode is TransportMode.Pedestrian or TransportMode.Bicycle,
        RoadType.DirtRoad => mode is TransportMode.Pedestrian or TransportMode.Bicycle or TransportMode.Car,
        RoadType.AsphaltRoad => mode is TransportMode.Pedestrian or TransportMode.Bicycle or TransportMode.Car or TransportMode.Bus,
        RoadType.Highway => mode is TransportMode.Car or TransportMode.Bus,
        RoadType.Bridge => mode is TransportMode.Pedestrian or TransportMode.Bicycle or TransportMode.Car or TransportMode.Bus,
        RoadType.RailTrack => mode is TransportMode.Rail,
        _ => false
    };

    /// <summary>
    /// Базовая скорость транспорта (клеток в игровой час) по умолчанию.
    /// </summary>
    public static double GetDefaultVehicleSpeed(TransportMode mode) => mode switch
    {
        TransportMode.Pedestrian => 5.0,
        TransportMode.Bicycle => 15.0,
        TransportMode.Car => 45.0,
        TransportMode.Bus => 30.0,
        TransportMode.Rail => 70.0,
        TransportMode.Ship => 25.0,
        TransportMode.Air => 140.0,
        _ => 20.0
    };
}