
using TownSystem.FireService.Models;
using TownSystem.SharedLib.Core;

namespace TownSystem.FireService.Services;

/// <summary>
/// Управление пожарными станциями и пожарно-спасательными командами.
/// </summary>
public interface IFireServiceManagementService
{
    /// <summary>
    /// Зарегистрированные пожарные станции.
    /// </summary>
    IReadOnlyCollection<FireStation> Stations { get; }

    /// <summary>
    /// Зарегистрированные пожарно-спасательные команды.
    /// </summary>
    IReadOnlyCollection<RescueTeam> Teams { get; }

    /// <summary>
    /// Регистрирует пожарную станцию в общем реестре зданий.
    /// </summary>
    bool TryRegisterStation(FireStation station);

    /// <summary>
    /// Удаляет пожарную станцию из общего реестра зданий.
    /// </summary>
    bool TryRemoveStation(EntityId stationId);

    /// <summary>
    /// Закрепляет команду за пожарной станцией.
    /// </summary>
    bool TryAssignTeam(EntityId stationId, RescueTeam team);

    /// <summary>
    /// Перемещает свободную команду на другую пожарную станцию.
    /// </summary>
    bool TryMoveTeamToStation(EntityId teamId, EntityId targetStationId);

    /// <summary>
    /// Удаляет пожарную команду, если она не находится на выезде.
    /// </summary>
    bool TryRemoveTeam(EntityId teamId);

    /// <summary>
    /// Отправляет свободную команду на происшествие.
    /// </summary>
    bool TryDispatchTeam(EntityId teamId);

    /// <summary>
    /// Освобождает команду после завершения вызова.
    /// </summary>
    bool ReleaseTeam(EntityId teamId);

    /// <summary>
    /// Наносит повреждения пожарной станции.
    /// </summary>
    bool ApplyStationDamage(EntityId stationId, double amount);

    /// <summary>
    /// Ремонтирует пожарную станцию.
    /// </summary>
    bool RepairStation(EntityId stationId, double amount);

    /// <summary>
    /// Изменяет состояние дежурства сотрудника.
    /// </summary>
    bool SetFirefighterDuty(EntityId firefighterId, bool isOnDuty);

    /// <summary>
    /// Добавляет пожарного в существующую команду.
    /// </summary>
    bool TryAddFirefighterToTeam(
        EntityId teamId,
        Firefighter firefighter);

    /// <summary>
    /// Удаляет пожарного из команды.
    /// </summary>
    bool TryRemoveFirefighterFromTeam(
        EntityId teamId,
        EntityId firefighterId);


    /// <summary>
    /// Возвращает команды, закреплённые за станцией.
    /// </summary>
    IReadOnlyCollection<RescueTeam> GetTeamsAtStation(EntityId stationId);

    /// <summary>
    /// Возвращает всех пожарных, закреплённых за станцией.
    /// </summary>
    IReadOnlyCollection<Firefighter> GetFirefightersAtStation(EntityId stationId);

    /// <summary>
    /// Находит пожарного по идентификатору.
    /// </summary>
    Firefighter? FindFirefighter(EntityId firefighterId);

    /// <summary>
    /// Находит команду, в которой состоит пожарный.
    /// </summary>
    RescueTeam? FindTeamForFirefighter(EntityId firefighterId);

    /// <summary>
    /// Возвращает сводную информацию о состоянии станции.
    /// </summary>
    FireStationOverview? GetStationOverview(EntityId stationId);

    /// <summary>
    /// Находит пожарную станцию.
    /// </summary>
    FireStation? FindStation(EntityId id);

    /// <summary>
    /// Находит пожарную команду.
    /// </summary>
    RescueTeam? FindTeam(EntityId id);

    /// <summary>
    /// Возвращает общую статистику пожарной службы.
    /// </summary>
    FireServiceOverview GetServiceOverview();
}
