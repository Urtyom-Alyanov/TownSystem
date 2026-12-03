
using TownSystem.FireService.Models;
using TownSystem.SharedLib.Contracts;
using TownSystem.SharedLib.Core;
using TownSystem.FireService.Events;
using TownSystem.SharedLib.Events;

namespace TownSystem.FireService.Services;

public sealed class FireServiceManagementService
    : IFireServiceManagementService
{
    private IBuildingRegistry? _buildingRegistry;

    private readonly Dictionary<EntityId, FireStation> _stations = new();
    private readonly Dictionary<EntityId, RescueTeam> _teams = new();
    private readonly IEventBus _events;

    public FireServiceManagementService(IEventBus events)
    {
        _events = events ?? throw new ArgumentNullException(nameof(events));
    }

    /// <summary>
    /// Подключает общий реестр зданий после инициализации мира.
    /// </summary>
    internal void SetBuildingRegistry(IBuildingRegistry buildingRegistry)
    {
        ArgumentNullException.ThrowIfNull(buildingRegistry);

        if (_buildingRegistry is not null)
            throw new InvalidOperationException(
                "Реестр зданий уже подключён.");

        _buildingRegistry = buildingRegistry;
    }

    public IReadOnlyCollection<FireStation> Stations =>
        _stations.Values.ToArray();

    public IReadOnlyCollection<RescueTeam> Teams =>
        _teams.Values.ToArray();

    public bool TryRegisterStation(FireStation station)
    {
        ArgumentNullException.ThrowIfNull(station);

        if (_stations.ContainsKey(station.Id))
            return false;

        if (_buildingRegistry is null)
            throw new InvalidOperationException(
                "Реестр зданий ещё не подключён.");

        if (!_buildingRegistry.TryAdd(station))
            return false;

        _stations.Add(station.Id, station);
        _events.Publish(new FireServiceStateChanged(
            FireServiceChangeKind.StationRegistered,
            station.Id));
        return true;
    }

    public bool TryRemoveStation(EntityId stationId)
    {
        if (!_stations.ContainsKey(stationId) ||
            _buildingRegistry is null)
        {
            return false;
        }

        return _buildingRegistry.Remove(stationId);
    }

    public bool ApplyStationDamage(EntityId stationId, double amount)
    {
        if (!_stations.TryGetValue(stationId, out FireStation? station))
            return false;

        station.ApplyDamage(amount);
        _events.Publish(new FireServiceStateChanged(
            FireServiceChangeKind.StationDamaged,
            stationId));
        return true;
    }

    public bool RepairStation(EntityId stationId, double amount)
    {
        if (!_stations.TryGetValue(stationId, out FireStation? station))
            return false;

        station.Repair(amount);
        _events.Publish(new FireServiceStateChanged(
            FireServiceChangeKind.StationRepaired,
            stationId));
        return true;
    }

    public bool TryAssignTeam(EntityId stationId, RescueTeam team)
    {
        ArgumentNullException.ThrowIfNull(team);

        if (!_stations.TryGetValue(stationId, out FireStation? station))
            return false;

        if (_teams.ContainsKey(team.Id))
            return false;

        if (team.StationId is not null && team.StationId != stationId)
            return false;

        if (!station.IsOperational)
            return false;

        int currentMembers = _teams.Values
            .Where(t => t.StationId == stationId)
            .Sum(t => t.Members.Count);

        if (currentMembers + team.Members.Count > station.Capacity)
            return false;

        var existingFirefighterIds = _teams.Values
            .SelectMany(t => t.Members)
            .Select(member => member.Id)
            .ToHashSet();

        if (team.Members.Any(member =>
                existingFirefighterIds.Contains(member.Id)))
        {
            return false;
        }

        team.AssignToStation(stationId);
        _events.Publish(new FireServiceStateChanged(
            FireServiceChangeKind.TeamAssignedToStation,
            team.Id));
        _teams.Add(team.Id, team);

        return true;
    }

    public bool TryMoveTeamToStation(
    EntityId teamId,
    EntityId targetStationId)
    {
        if (!_teams.TryGetValue(teamId, out RescueTeam? team))
            return false;

        if (!_stations.TryGetValue(
                targetStationId,
                out FireStation? targetStation))
            return false;

        // Нельзя перемещать команду во время выезда.
        if (team.Status != RescueTeamStatus.Available)
            return false;

        // Команда уже находится на этой станции.
        if (team.StationId == targetStationId)
            return true;

        if (!targetStation.IsOperational)
            return false;

        // Проверяем свободную вместимость целевой станции.
        long currentMembers = _teams.Values
            .Where(existingTeam =>
                existingTeam.Id != teamId &&
                existingTeam.StationId == targetStationId)
            .Sum(existingTeam => existingTeam.Members.Count);

        if (currentMembers + team.Members.Count > targetStation.Capacity)
            return false;

        if (!team.TryUnassignFromStation())
            return false;

        team.AssignToStation(targetStationId);
        _events.Publish(new FireServiceStateChanged(
            FireServiceChangeKind.TeamMoved,
            team.Id));

        return true;
    }
    public bool TryAddFirefighterToTeam(
    EntityId teamId,
    Firefighter firefighter)
    {
        ArgumentNullException.ThrowIfNull(firefighter);

        if (!_teams.TryGetValue(teamId, out RescueTeam? team))
            return false;

        if (team.Status != RescueTeamStatus.Available)
            return false;

        // Проверяем, что сотрудник ещё не состоит в другой команде.
        bool alreadyAssigned = _teams.Values
            .SelectMany(existingTeam => existingTeam.Members)
            .Any(member => member.Id == firefighter.Id);

        if (alreadyAssigned)
            return false;

        // Проверяем вместимость станции.
        if (team.StationId is EntityId stationId)
        {
            if (!_stations.TryGetValue(
                    stationId,
                    out FireStation? station))
                return false;

            long currentMembers = _teams.Values
                .Where(existingTeam =>
                    existingTeam.StationId == stationId)
                .Sum(existingTeam => existingTeam.Members.Count);

            if (currentMembers + 1 > station.Capacity)
                return false;
        }

        if (!team.TryAddMember(firefighter))
            return false;

        _events.Publish(new FireServiceStateChanged(
            FireServiceChangeKind.FirefighterAdded,
            firefighter.Id));

        return true;
    }

    public bool TryRemoveFirefighterFromTeam(
        EntityId teamId,
        EntityId firefighterId)
    {
        if (!_teams.TryGetValue(teamId, out RescueTeam? team))
            return false;

        Firefighter? firefighter = team.Members.FirstOrDefault(
            member => member.Id == firefighterId);

        if (firefighter is null ||
            !team.TryRemoveMember(firefighterId))
        {
            return false;
        }

        _events.Publish(new FireServiceStateChanged(
            FireServiceChangeKind.FirefighterRemoved,
            firefighterId));

        return true;
    }

    /// <summary>
    /// Обрабатывает удаление пожарной станции из общего реестра.
    /// </summary>
    internal bool RemoveStation(EntityId stationId)
    {
        if (!_stations.Remove(stationId))
            return false;

        foreach (var team in _teams.Values.Where(
                     team => team.StationId == stationId))
        {
            // Команды, которые не находятся на выезде,
            // освобождаются от привязки к станции.
            team.TryUnassignFromStation();
        }
        _events.Publish(new FireServiceStateChanged(
            FireServiceChangeKind.StationRemoved,
            stationId));
        return true;
    }

    public bool TryDispatchTeam(EntityId teamId)
    {
        if (!_teams.TryGetValue(teamId, out RescueTeam? team))
            return false;

        if (team.StationId is null)
            return false;

        if (!_stations.TryGetValue(
                team.StationId.Value,
                out FireStation? station))
            return false;

        if (!station.IsOperational)
            return false;

        if (!team.TryDispatch())
            return false;

        _events.Publish(new FireServiceStateChanged(
            FireServiceChangeKind.TeamDispatched,
            teamId));

        return true;
    }
    public bool SetFirefighterDuty(
    EntityId firefighterId,
    bool isOnDuty)
    {
        Firefighter? firefighter = _teams.Values
            .SelectMany(team => team.Members)
            .FirstOrDefault(member => member.Id == firefighterId);

        if (firefighter is null)
            return false;

        if (!firefighter.TrySetOnDuty(isOnDuty))
            return false;

        _events.Publish(new FireServiceStateChanged(
            FireServiceChangeKind.FirefighterDutyChanged,
            firefighterId));

        return true;
    }

    public bool ReleaseTeam(EntityId teamId)
    {
        if (!_teams.TryGetValue(teamId, out RescueTeam? team))
            return false;

        if (team.Status != RescueTeamStatus.Dispatched)
            return false;

        team.Release();

        // Если станцию снесли во время выезда,
        // после возвращения команда отвязывается от неё.
        if (team.StationId is EntityId stationId &&
            !_stations.ContainsKey(stationId))
        {
            team.TryUnassignFromStation();
        }
        _events.Publish(new FireServiceStateChanged(
            FireServiceChangeKind.TeamReturned,
            teamId));
        return true;
    }

    public bool TryRemoveTeam(EntityId teamId)
    {
        if (!_teams.TryGetValue(teamId, out RescueTeam? team))
            return false;

        if (!team.TryUnassignFromStation())
            return false;

        if (!_teams.Remove(teamId))
            return false;

        _events.Publish(new FireServiceStateChanged(
            FireServiceChangeKind.TeamRemoved,
            teamId));

        return true;
    }

    /// <summary>
    /// Восстанавливает станции и команды из сохранения.
    /// Существующие станции заменяются восстановленными через общий реестр зданий.
    /// </summary>
    internal void RestoreState(
        IEnumerable<FireStation> stations,
        IEnumerable<(RescueTeam Team, EntityId? StationId, bool IsDispatched)> teams)
    {
        ArgumentNullException.ThrowIfNull(stations);
        ArgumentNullException.ThrowIfNull(teams);

        if (_buildingRegistry is null)
            throw new InvalidOperationException(
                "Реестр зданий ещё не подключён. Нельзя загрузить пожарные станции.");

        FireStation[] restoredStations = stations.ToArray();
        var restoredTeams = teams.ToArray();

        var stationIds = restoredStations
            .Select(station => station.Id)
            .ToHashSet();

        if (stationIds.Count != restoredStations.Length)
            throw new InvalidDataException(
                "В сохранении повторяется идентификатор пожарной станции.");

        if (restoredTeams.Select(item => item.Team.Id).Distinct().Count() !=
            restoredTeams.Length)
        {
            throw new InvalidDataException(
                "В сохранении повторяется идентификатор пожарной команды.");
        }

        var firefighterIds = new HashSet<EntityId>();
        var membersPerStation = new Dictionary<EntityId, int>();

        foreach (var item in restoredTeams)
        {
            foreach (Firefighter member in item.Team.Members)
            {
                if (!firefighterIds.Add(member.Id))
                    throw new InvalidDataException(
                        $"Пожарный {member.Id} указан более чем в одной команде.");

                if (item.IsDispatched && !member.IsOnDuty)
                    throw new InvalidDataException(
                        "В сохранении на выезде находится команда с недежурным сотрудником.");
            }

            if (item.StationId is EntityId stationId)
            {
                if (!stationIds.Contains(stationId) && !item.IsDispatched)
                    throw new InvalidDataException(
                        "Команда привязана к отсутствующей станции, но не находится на выезде.");

                if (stationIds.Contains(stationId))
                {
                    int currentCount = membersPerStation.GetValueOrDefault(stationId);
                    int nextCount = currentCount + item.Team.Members.Count;
                    FireStation station = restoredStations.Single(
                        candidate => candidate.Id == stationId);

                    if (nextCount > station.Capacity)
                        throw new InvalidDataException(
                            $"Превышена вместимость пожарной станции {station.Name}.");

                    membersPerStation[stationId] = nextCount;
                }
            }
            else if (item.IsDispatched)
            {
                throw new InvalidDataException(
                    "Команда на выезде не привязана к пожарной станции.");
            }
        }

        // Удаляем ранее загруженные станции из общего реестра.
        foreach (EntityId stationId in _stations.Keys.ToArray())
            _buildingRegistry.Remove(stationId);

        _stations.Clear();
        _teams.Clear();

        foreach (FireStation station in restoredStations)
        {
            if (!_buildingRegistry.TryAdd(station))
                throw new InvalidDataException(
                    $"Не удалось восстановить пожарную станцию '{station.Name}' в общем реестре зданий.");

            _stations.Add(station.Id, station);
        }

        foreach (var item in restoredTeams)
        {
            if (item.StationId is EntityId stationId)
                item.Team.AssignToStation(stationId);

            _teams.Add(item.Team.Id, item.Team);

            if (item.IsDispatched && !item.Team.TryDispatch())
                throw new InvalidDataException(
                    $"Не удалось восстановить выезд пожарной команды {item.Team.Id}.");
        }
    }


    public IReadOnlyCollection<RescueTeam> GetTeamsAtStation(
        EntityId stationId)
    {
        if (!_stations.ContainsKey(stationId))
            return Array.Empty<RescueTeam>();

        return _teams.Values
            .Where(team => team.StationId == stationId)
            .ToArray();
    }

    public IReadOnlyCollection<Firefighter> GetFirefightersAtStation(
        EntityId stationId)
    {
        return GetTeamsAtStation(stationId)
            .SelectMany(team => team.Members)
            .ToArray();
    }

    public Firefighter? FindFirefighter(EntityId firefighterId)
    {
        return _teams.Values
            .SelectMany(team => team.Members)
            .FirstOrDefault(member => member.Id == firefighterId);
    }

    public RescueTeam? FindTeamForFirefighter(EntityId firefighterId)
    {
        return _teams.Values.FirstOrDefault(
            team => team.Members.Any(
                member => member.Id == firefighterId));
    }

    public FireStationOverview? GetStationOverview(EntityId stationId)
    {
        if (!_stations.TryGetValue(stationId, out FireStation? station))
            return null;

        RescueTeam[] teams = GetTeamsAtStation(stationId).ToArray();

        int firefighterCount = teams.Sum(team => team.Members.Count);

        bool isOperational = station.IsOperational;

        int availableTeamCount = isOperational
            ? teams.Count(team => team.IsAvailable)
            : 0;

        int availableFirefighterCount = isOperational
            ? teams.Sum(team => team.AvailableMemberCount)
            : 0;

        long freeCapacity = Math.Max(
            0L,
            (long)station.Capacity - firefighterCount);

        return new FireStationOverview(
            station,
            teams.Length,
            firefighterCount,
            availableTeamCount,
            availableFirefighterCount,
            freeCapacity,
            isOperational);
    }


    public FireServiceOverview GetServiceOverview()
    {
        FireStation[] stations = _stations.Values.ToArray();
        RescueTeam[] teams = _teams.Values.ToArray();

        Firefighter[] firefighters = teams
            .SelectMany(team => team.Members)
            .ToArray();

        int operationalStationCount = stations.Count(
            station => station.IsOperational);

        int availableTeamCount = teams.Count(team =>
            team.IsAvailable &&
            team.StationId is EntityId stationId &&
            _stations.TryGetValue(stationId, out FireStation? station) &&
            station.IsOperational);

        int dispatchedTeamCount = teams.Count(
            team => team.Status == RescueTeamStatus.Dispatched);

        long totalCapacity = stations.Sum(
            station => (long)station.Capacity);

        long occupiedCapacity = teams
            .Where(team =>
                team.StationId is EntityId stationId &&
                _stations.ContainsKey(stationId))
            .Sum(team => (long)team.Members.Count);

        long freeCapacity = Math.Max(
            0L,
            totalCapacity - occupiedCapacity);

        return new FireServiceOverview(
            stations.Length,
            operationalStationCount,
            teams.Length,
            availableTeamCount,
            dispatchedTeamCount,
            firefighters.Length,
            firefighters.Count(firefighter => firefighter.IsOnDuty),
            firefighters.Count(firefighter => firefighter.IsAvailable),
            totalCapacity,
            occupiedCapacity,
            freeCapacity);
    }


    public FireStation? FindStation(EntityId id)
    {
        return _stations.GetValueOrDefault(id);
    }

    public RescueTeam? FindTeam(EntityId id)
    {
        return _teams.GetValueOrDefault(id);
    }
}
