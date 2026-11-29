
using TownSystem.SharedLib.Core;

namespace TownSystem.FireService.Services;

/// <summary>
/// Предоставляет информацию о распределении пожарных вызовов.
/// </summary>
public interface IFireServiceDispatchService
{
    /// <summary>
    /// Активные назначения: идентификатор происшествия и команды.
    /// </summary>
    IReadOnlyDictionary<Guid, EntityId> ActiveAssignments { get; }

    /// <summary>
    /// Идентификаторы происшествий, ожидающих назначения команды.
    /// </summary>
    IReadOnlyCollection<Guid> PendingEmergencyIds { get; }

    /// <summary>
    /// Возвращает команду, назначенную на происшествие.
    /// </summary>
    bool TryGetAssignedTeam(Guid emergencyId, out EntityId teamId);
}
