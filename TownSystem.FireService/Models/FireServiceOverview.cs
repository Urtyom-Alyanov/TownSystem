
namespace TownSystem.FireService.Models;

/// <summary>
/// Общая сводка о состоянии пожарной службы.
/// </summary>
public sealed record FireServiceOverview(
    int StationCount,
    int OperationalStationCount,
    int TeamCount,
    int AvailableTeamCount,
    int DispatchedTeamCount,
    int FirefighterCount,
    int OnDutyFirefighterCount,
    int AvailableFirefighterCount,
    long TotalCapacity,
    long OccupiedCapacity,
    long FreeCapacity);
