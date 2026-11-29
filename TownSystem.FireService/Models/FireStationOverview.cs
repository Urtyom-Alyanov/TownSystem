
namespace TownSystem.FireService.Models;

/// <summary>
/// Сводная информация о загрузке и готовности пожарной станции.
/// </summary>
public sealed record FireStationOverview(
    FireStation Station,
    int TeamCount,
    int FirefighterCount,
    int AvailableTeamCount,
    int AvailableFirefighterCount,
    long FreeCapacity,
    bool IsOperational);
