using TownSystem.SharedLib.Core;
using TownSystem.SharedLib.Events;

namespace TownSystem.FireService.Events;

/// <summary>
/// Причина изменения состояния пожарной службы.
/// </summary>
public enum FireServiceChangeKind
{
    StationRegistered,
    StationRemoved,
    StationDamaged,
    StationRepaired,

    TeamAssignedToStation,
    TeamMoved,
    TeamRemoved,
    TeamDispatched,
    TeamReturned,

    FirefighterAdded,
    FirefighterRemoved,
    FirefighterDutyChanged,

    PendingEmergencyAdded,
    PendingEmergencyRemoved,
    EmergencyAssigned,
    EmergencyUnassigned,

    StateRestored
}

/// <summary>
/// Уведомление об изменении состояния пожарной службы.
/// </summary>
public sealed record FireServiceStateChanged(
    FireServiceChangeKind ChangeKind,
    EntityId? EntityId = null,
    Guid? EmergencyId = null) : IWorldEvent;