using TownSystem.FireService.Events;
using TownSystem.FireService.Models;
using TownSystem.FireService.Services;
using TownSystem.SharedLib.Core;
using TownSystem.SharedLib.Events;

namespace TownSystem.FireService.Tests;

public sealed class FireServiceManagementServiceTests
{
    // --- Неподключённый реестр ---

    [Fact]
    public void Constructor_NullEventBus_Throws()
    {
        Assert.Throws<ArgumentNullException>(
            () => new FireServiceManagementService(null!));
    }

    [Fact]
    public void TryRegisterStation_WithoutRegistry_Throws()
    {
        var service = new FireServiceManagementService(new EventBus());

        Assert.Throws<InvalidOperationException>(() =>
            service.TryRegisterStation(CreateStation()));

        Assert.Empty(service.Stations);
        Assert.Empty(service.Teams);
    }

    [Fact]
    public void TryRemoveStation_WithoutRegistry_ReturnsFalse()
    {
        var service = new FireServiceManagementService(new EventBus());

        Assert.False(service.TryRemoveStation(EntityId.New()));
    }

    // --- Станции ---

    [Fact]
    public void TryRegisterStation_Null_Throws()
    {
        var world = TestWorld.Create();

        Assert.Throws<ArgumentNullException>(
            () => world.FireService.TryRegisterStation(null!));
    }

    [Fact]
    public void TryRegisterStation_NewStation_PublishesEvent()
    {
        var world = TestWorld.Create();
        var changes = world.CaptureStateChanges();
        var station = CreateStation();

        Assert.True(world.FireService.TryRegisterStation(station));

        Assert.Equal(station, Assert.Single(world.FireService.Stations));
        Assert.Equal(station, world.FireService.FindStation(station.Id));
        Assert.Same(station, world.BuildingRegistry.Find(station.Id));

        var change = Assert.Single(changes);
        Assert.Equal(FireServiceChangeKind.StationRegistered, change.ChangeKind);
        Assert.Equal(station.Id, change.EntityId);
    }

    [Fact]
    public void TryRegisterStation_DuplicateId_ReturnsFalse()
    {
        var world = TestWorld.Create();
        var station = CreateStation();

        Assert.True(world.FireService.TryRegisterStation(station));
        Assert.False(world.FireService.TryRegisterStation(station));

        Assert.Single(world.FireService.Stations);
    }

    [Fact]
    public void TryRegisterStation_BuildingAlreadyInRegistry_ReturnsFalse()
    {
        var world = TestWorld.Create();
        var station = CreateStation();

        Assert.True(world.BuildingRegistry.TryAdd(station));
        Assert.False(world.FireService.TryRegisterStation(station));

        Assert.Empty(world.FireService.Stations);
    }

    [Fact]
    public void TryRemoveStation_Unknown_ReturnsFalse()
    {
        var world = TestWorld.Create();

        Assert.False(world.FireService.TryRemoveStation(EntityId.New()));
    }

    [Fact]
    public void TryRemoveStation_Known_RemovesStationAndPublishesEvent()
    {
        var world = TestWorld.Create();
        var station = world.AddStation();
        var changes = world.CaptureStateChanges();

        Assert.True(world.FireService.TryRemoveStation(station.Id));

        Assert.Null(world.FireService.FindStation(station.Id));
        Assert.Null(world.BuildingRegistry.Find(station.Id));
        Assert.DoesNotContain(
            world.FireService.Stations,
            s => s.Id == station.Id);

        var change = Assert.Single(changes);
        Assert.Equal(FireServiceChangeKind.StationRemoved, change.ChangeKind);
        Assert.Equal(station.Id, change.EntityId);
    }

    [Fact]
    public void ApplyStationDamage_Unknown_ReturnsFalse()
    {
        var world = TestWorld.Create();

        Assert.False(
            world.FireService.ApplyStationDamage(EntityId.New(), 0.5));
    }

    [Fact]
    public void ApplyStationDamage_Known_IncreasesWearAndPublishesEvent()
    {
        var world = TestWorld.Create();
        var station = world.AddStation(wear: 0.25);
        var changes = world.CaptureStateChanges();

        Assert.True(
            world.FireService.ApplyStationDamage(station.Id, 0.25));

        Assert.Equal(0.5, station.Wear);

        var change = Assert.Single(changes);
        Assert.Equal(FireServiceChangeKind.StationDamaged, change.ChangeKind);
        Assert.Equal(station.Id, change.EntityId);
    }

    [Fact]
    public void ApplyStationDamage_InvalidAmount_Throws()
    {
        var world = TestWorld.Create();
        var station = world.AddStation();
        var changes = world.CaptureStateChanges();

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            world.FireService.ApplyStationDamage(station.Id, -1));

        Assert.Equal(0, station.Wear);
        Assert.Empty(changes);
    }

    [Fact]
    public void RepairStation_Unknown_ReturnsFalse()
    {
        var world = TestWorld.Create();

        Assert.False(world.FireService.RepairStation(EntityId.New(), 0.5));
    }

    [Fact]
    public void RepairStation_Known_ReducesWearAndPublishesEvent()
    {
        var world = TestWorld.Create();
        var station = world.AddStation(wear: 0.5);
        var changes = world.CaptureStateChanges();

        Assert.True(world.FireService.RepairStation(station.Id, 0.25));

        Assert.Equal(0.25, station.Wear);

        var change = Assert.Single(changes);
        Assert.Equal(FireServiceChangeKind.StationRepaired, change.ChangeKind);
        Assert.Equal(station.Id, change.EntityId);
    }

    [Fact]
    public void RepairStation_InvalidAmount_Throws()
    {
        var world = TestWorld.Create();
        var station = world.AddStation(wear: 0.5);
        var changes = world.CaptureStateChanges();

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            world.FireService.RepairStation(station.Id, double.NaN));

        Assert.Equal(0.5, station.Wear);
        Assert.Empty(changes);
    }

    // --- Назначение команд ---

    [Fact]
    public void TryAssignTeam_Null_Throws()
    {
        var world = TestWorld.Create();
        var station = world.AddStation();

        Assert.Throws<ArgumentNullException>(() =>
            world.FireService.TryAssignTeam(station.Id, null!));
    }

    [Fact]
    public void TryAssignTeam_UnknownStation_ReturnsFalse()
    {
        var world = TestWorld.Create();
        var team = TestWorld.CreateTeam();

        Assert.False(
            world.FireService.TryAssignTeam(EntityId.New(), team));
        Assert.Empty(world.FireService.Teams);
    }

    [Fact]
    public void TryAssignTeam_Success_PublishesEvent()
    {
        var world = TestWorld.Create();
        var station = world.AddStation();
        var team = TestWorld.CreateTeam();
        var changes = world.CaptureStateChanges();

        Assert.True(
            world.FireService.TryAssignTeam(station.Id, team));

        Assert.Equal(station.Id, team.StationId);
        Assert.Same(team, Assert.Single(world.FireService.Teams));
        Assert.Equal(
            new[] { team },
            world.FireService.GetTeamsAtStation(station.Id));

        var change = Assert.Single(changes);
        Assert.Equal(
            FireServiceChangeKind.TeamAssignedToStation,
            change.ChangeKind);
        Assert.Equal(team.Id, change.EntityId);
    }

    [Fact]
    public void TryAssignTeam_DuplicateTeamId_ReturnsFalse()
    {
        var world = TestWorld.Create();
        var station = world.AddStation();
        var team = TestWorld.CreateTeam();

        Assert.True(
            world.FireService.TryAssignTeam(station.Id, team));

        var duplicate = TestWorld.CreateTeam(id: team.Id);

        Assert.False(
            world.FireService.TryAssignTeam(station.Id, duplicate));
        Assert.Single(world.FireService.Teams);
    }

    [Fact]
    public void TryAssignTeam_TeamBoundToOtherStation_ReturnsFalse()
    {
        var world = TestWorld.Create();
        var stationA = world.AddStation("Станция А");
        var stationB = world.AddStation("Станция Б");
        var team = TestWorld.CreateTeam();

        Assert.True(
            world.FireService.TryAssignTeam(stationA.Id, team));
        Assert.False(
            world.FireService.TryAssignTeam(stationB.Id, team));

        Assert.Equal(stationA.Id, team.StationId);
    }

    [Fact]
    public void TryAssignTeam_DamagedStation_ReturnsFalse()
    {
        var world = TestWorld.Create();
        var station = world.AddStation(wear: 1);
        var team = TestWorld.CreateTeam();

        Assert.False(
            world.FireService.TryAssignTeam(station.Id, team));
        Assert.Empty(world.FireService.Teams);
    }

    [Fact]
    public void TryAssignTeam_CapacityExceeded_ReturnsFalse()
    {
        var world = TestWorld.Create();
        var station = world.AddStation(capacity: 2);
        var team = TestWorld.CreateTeam(memberCount: 3);

        Assert.False(
            world.FireService.TryAssignTeam(station.Id, team));
        Assert.Empty(world.FireService.Teams);
    }

    [Fact]
    public void TryAssignTeam_DuplicateFirefighter_ReturnsFalse()
    {
        var world = TestWorld.Create();
        var station = world.AddStation();
        var firefighter = new Firefighter("Иван");

        var teamA = new RescueTeam(
            "Команда А",
            new[] { firefighter });
        var teamB = new RescueTeam(
            "Команда Б",
            new[] { firefighter });

        Assert.True(
            world.FireService.TryAssignTeam(station.Id, teamA));
        Assert.False(
            world.FireService.TryAssignTeam(station.Id, teamB));

        Assert.Single(world.FireService.Teams);
    }

    // --- Перемещение команд ---

    [Fact]
    public void TryMoveTeamToStation_UnknownTeam_ReturnsFalse()
    {
        var world = TestWorld.Create();
        var station = world.AddStation();

        Assert.False(world.FireService.TryMoveTeamToStation(
            EntityId.New(),
            station.Id));
    }

    [Fact]
    public void TryMoveTeamToStation_UnknownStation_ReturnsFalse()
    {
        var world = TestWorld.Create();
        var station = world.AddStation();
        var team = world.AddTeam(station);

        Assert.False(world.FireService.TryMoveTeamToStation(
            team.Id,
            EntityId.New()));

        Assert.Equal(station.Id, team.StationId);
    }

    [Fact]
    public void TryMoveTeamToStation_DispatchedTeam_ReturnsFalse()
    {
        var world = TestWorld.Create();
        var stationA = world.AddStation("Станция А");
        var stationB = world.AddStation("Станция Б");
        var team = world.AddTeam(stationA);

        Assert.True(world.FireService.TryDispatchTeam(team.Id));
        Assert.False(world.FireService.TryMoveTeamToStation(
            team.Id,
            stationB.Id));

        Assert.Equal(stationA.Id, team.StationId);
        Assert.Equal(RescueTeamStatus.Dispatched, team.Status);
    }

    [Fact]
    public void TryMoveTeamToStation_SameStation_ReturnsTrue()
    {
        var world = TestWorld.Create();
        var station = world.AddStation();
        var team = world.AddTeam(station);
        var changes = world.CaptureStateChanges();

        Assert.True(world.FireService.TryMoveTeamToStation(
            team.Id,
            station.Id));

        Assert.Equal(station.Id, team.StationId);
        Assert.DoesNotContain(
            changes,
            c => c.ChangeKind == FireServiceChangeKind.TeamMoved);
    }

    [Fact]
    public void TryMoveTeamToStation_DamagedTarget_ReturnsFalse()
    {
        var world = TestWorld.Create();
        var station = world.AddStation();
        var target = world.AddStation("Цель", wear: 1);
        var team = world.AddTeam(station);

        Assert.False(world.FireService.TryMoveTeamToStation(
            team.Id,
            target.Id));

        Assert.Equal(station.Id, team.StationId);
    }

    [Fact]
    public void TryMoveTeamToStation_CapacityExceeded_ReturnsFalse()
    {
        var world = TestWorld.Create();
        var source = world.AddStation("Источник", capacity: 10);
        var target = world.AddStation("Цель", capacity: 2);
        var team = world.AddTeam(source, memberCount: 3);

        Assert.False(world.FireService.TryMoveTeamToStation(
            team.Id,
            target.Id));

        Assert.Equal(source.Id, team.StationId);
    }

    [Fact]
    public void TryMoveTeamToStation_Success_PublishesEvent()
    {
        var world = TestWorld.Create();
        var source = world.AddStation("Источник");
        var target = world.AddStation("Цель");
        var team = world.AddTeam(source);
        var changes = world.CaptureStateChanges();

        Assert.True(world.FireService.TryMoveTeamToStation(
            team.Id,
            target.Id));

        Assert.Equal(target.Id, team.StationId);

        var change = Assert.Single(changes);
        Assert.Equal(FireServiceChangeKind.TeamMoved, change.ChangeKind);
        Assert.Equal(team.Id, change.EntityId);
    }

    // --- Пожарные в командах ---

    [Fact]
    public void TryAddFirefighterToTeam_Null_Throws()
    {
        var world = TestWorld.Create();
        var station = world.AddStation();
        var team = world.AddTeam(station);

        Assert.Throws<ArgumentNullException>(() =>
            world.FireService.TryAddFirefighterToTeam(team.Id, null!));
    }

    [Fact]
    public void TryAddFirefighterToTeam_UnknownTeam_ReturnsFalse()
    {
        var world = TestWorld.Create();

        Assert.False(world.FireService.TryAddFirefighterToTeam(
            EntityId.New(),
            new Firefighter("Иван")));
    }

    [Fact]
    public void TryAddFirefighterToTeam_DispatchedTeam_ReturnsFalse()
    {
        var world = TestWorld.Create();
        var station = world.AddStation();
        var team = world.AddTeam(station);

        Assert.True(world.FireService.TryDispatchTeam(team.Id));
        Assert.False(world.FireService.TryAddFirefighterToTeam(
            team.Id,
            new Firefighter("Иван")));

        Assert.Single(team.Members);
    }

    [Fact]
    public void TryAddFirefighterToTeam_InOtherTeam_ReturnsFalse()
    {
        var world = TestWorld.Create();
        var station = world.AddStation();
        var firefighter = new Firefighter("Иван");
        var teamA = world.AddTeam(station, "Команда А");
        var teamB = world.AddTeam(station, "Команда Б");

        Assert.True(world.FireService.TryAddFirefighterToTeam(
            teamA.Id,
            firefighter));

        // Иван уже состоит в команде А.
        Assert.False(world.FireService.TryAddFirefighterToTeam(
            teamB.Id,
            new Firefighter("Иван", id: firefighter.Id)));

        Assert.Equal(2, teamA.Members.Count);
        Assert.Single(teamB.Members);
    }

    [Fact]
    public void TryAddFirefighterToTeam_InSameTeam_ReturnsFalse()
    {
        var world = TestWorld.Create();
        var station = world.AddStation();
        var team = world.AddTeam(station);
        var firefighter = Assert.Single(team.Members);

        Assert.False(world.FireService.TryAddFirefighterToTeam(
            team.Id,
            firefighter));

        Assert.Single(team.Members);
    }

    [Fact]
    public void TryAddFirefighterToTeam_CapacityExceeded_ReturnsFalse()
    {
        var world = TestWorld.Create();
        var station = world.AddStation(capacity: 2);
        var team = world.AddTeam(station, memberCount: 2);

        Assert.False(world.FireService.TryAddFirefighterToTeam(
            team.Id,
            new Firefighter("Новый")));

        Assert.Equal(2, team.Members.Count);
    }

    [Fact]
    public void TryAddFirefighterToTeam_Success_PublishesEvent()
    {
        var world = TestWorld.Create();
        var station = world.AddStation();
        var team = world.AddTeam(station);
        var firefighter = new Firefighter("Новый пожарный");
        var changes = world.CaptureStateChanges();

        Assert.True(world.FireService.TryAddFirefighterToTeam(
            team.Id,
            firefighter));

        Assert.Equal(2, team.Members.Count);
        Assert.Equal(
            2,
            world.FireService.GetFirefightersAtStation(station.Id).Count);

        var change = Assert.Single(changes);
        Assert.Equal(
            FireServiceChangeKind.FirefighterAdded,
            change.ChangeKind);
        Assert.Equal(firefighter.Id, change.EntityId);
    }

    [Fact]
    public void TryRemoveFirefighterFromTeam_UnknownTeam_ReturnsFalse()
    {
        var world = TestWorld.Create();

        Assert.False(world.FireService.TryRemoveFirefighterFromTeam(
            EntityId.New(),
            EntityId.New()));
    }

    [Fact]
    public void TryRemoveFirefighterFromTeam_UnknownMember_ReturnsFalse()
    {
        var world = TestWorld.Create();
        var station = world.AddStation();
        var team = world.AddTeam(station);

        Assert.False(world.FireService.TryRemoveFirefighterFromTeam(
            team.Id,
            EntityId.New()));

        Assert.Single(team.Members);
    }

    [Fact]
    public void TryRemoveFirefighterFromTeam_LastMember_ReturnsFalse()
    {
        var world = TestWorld.Create();
        var station = world.AddStation();
        var team = world.AddTeam(station);
        var firefighter = Assert.Single(team.Members);

        Assert.False(world.FireService.TryRemoveFirefighterFromTeam(
            team.Id,
            firefighter.Id));

        Assert.Single(team.Members);
    }

    [Fact]
    public void TryRemoveFirefighterFromTeam_DispatchedTeam_ReturnsFalse()
    {
        var world = TestWorld.Create();
        var station = world.AddStation();
        var team = world.AddTeam(station, memberCount: 2);
        var firefighter = team.Members[0];

        Assert.True(world.FireService.TryDispatchTeam(team.Id));
        Assert.False(world.FireService.TryRemoveFirefighterFromTeam(
            team.Id,
            firefighter.Id));

        Assert.Equal(2, team.Members.Count);
    }

    [Fact]
    public void TryRemoveFirefighterFromTeam_Success_PublishesEvent()
    {
        var world = TestWorld.Create();
        var station = world.AddStation();
        var team = world.AddTeam(station, memberCount: 2);
        var firefighter = team.Members[0];
        var changes = world.CaptureStateChanges();

        Assert.True(world.FireService.TryRemoveFirefighterFromTeam(
            team.Id,
            firefighter.Id));

        Assert.Single(team.Members);
        Assert.Null(world.FireService.FindFirefighter(firefighter.Id));

        var change = Assert.Single(changes);
        Assert.Equal(
            FireServiceChangeKind.FirefighterRemoved,
            change.ChangeKind);
        Assert.Equal(firefighter.Id, change.EntityId);
    }

    // --- Выезды ---

    [Fact]
    public void TryDispatchTeam_UnknownTeam_ReturnsFalse()
    {
        var world = TestWorld.Create();

        Assert.False(
            world.FireService.TryDispatchTeam(EntityId.New()));
    }

    [Fact]
    public void TryDispatchTeam_DamagedStation_ReturnsFalse()
    {
        var world = TestWorld.Create();
        var station = world.AddStation();
        var team = world.AddTeam(station);

        Assert.True(
            world.FireService.ApplyStationDamage(station.Id, 1));
        Assert.False(world.FireService.TryDispatchTeam(team.Id));

        Assert.Equal(RescueTeamStatus.Available, team.Status);
    }

    [Fact]
    public void TryDispatchTeam_AlreadyDispatched_ReturnsFalse()
    {
        var world = TestWorld.Create();
        var station = world.AddStation();
        var team = world.AddTeam(station);

        Assert.True(world.FireService.TryDispatchTeam(team.Id));
        Assert.False(world.FireService.TryDispatchTeam(team.Id));
    }

    [Fact]
    public void TryDispatchTeam_Success_PublishesEvent()
    {
        var world = TestWorld.Create();
        var station = world.AddStation();
        var team = world.AddTeam(station);
        var changes = world.CaptureStateChanges();

        Assert.True(world.FireService.TryDispatchTeam(team.Id));

        Assert.Equal(RescueTeamStatus.Dispatched, team.Status);
        Assert.False(team.IsAvailable);
        Assert.All(team.Members, m => Assert.False(m.IsAvailable));

        var change = Assert.Single(changes);
        Assert.Equal(
            FireServiceChangeKind.TeamDispatched,
            change.ChangeKind);
        Assert.Equal(team.Id, change.EntityId);
    }

    [Fact]
    public void SetFirefighterDuty_Unknown_ReturnsFalse()
    {
        var world = TestWorld.Create();

        Assert.False(world.FireService.SetFirefighterDuty(
            EntityId.New(),
            false));
    }

    [Fact]
    public void SetFirefighterDuty_ChangesDutyAndPublishesEvent()
    {
        var world = TestWorld.Create();
        var station = world.AddStation();
        var team = world.AddTeam(station);
        var firefighter = Assert.Single(team.Members);
        var changes = world.CaptureStateChanges();

        Assert.True(world.FireService.SetFirefighterDuty(
            firefighter.Id,
            false));

        Assert.False(firefighter.IsOnDuty);
        Assert.False(firefighter.IsAvailable);
        Assert.False(team.IsAvailable);

        Assert.True(world.FireService.SetFirefighterDuty(
            firefighter.Id,
            true));

        Assert.True(firefighter.IsOnDuty);
        Assert.True(firefighter.IsAvailable);

        Assert.Equal(2, changes.Count);
        Assert.All(
            changes,
            c => Assert.Equal(
                FireServiceChangeKind.FirefighterDutyChanged,
                c.ChangeKind));
    }

    [Fact]
    public void SetFirefighterDuty_EndShiftWhileDispatched_ReturnsFalse()
    {
        var world = TestWorld.Create();
        var station = world.AddStation();
        var team = world.AddTeam(station);
        var firefighter = Assert.Single(team.Members);

        Assert.True(world.FireService.TryDispatchTeam(team.Id));

        Assert.False(world.FireService.SetFirefighterDuty(
            firefighter.Id,
            false));

        Assert.True(firefighter.IsOnDuty);
        Assert.False(firefighter.IsAvailable);
    }

    [Fact]
    public void ReleaseTeam_Unknown_ReturnsFalse()
    {
        var world = TestWorld.Create();

        Assert.False(world.FireService.ReleaseTeam(EntityId.New()));
    }

    [Fact]
    public void ReleaseTeam_NotDispatched_ReturnsFalse()
    {
        var world = TestWorld.Create();
        var station = world.AddStation();
        var team = world.AddTeam(station);

        Assert.False(world.FireService.ReleaseTeam(team.Id));
        Assert.Equal(RescueTeamStatus.Available, team.Status);
    }

    [Fact]
    public void ReleaseTeam_Success_PublishesEvent()
    {
        var world = TestWorld.Create();
        var station = world.AddStation();
        var team = world.AddTeam(station);

        Assert.True(world.FireService.TryDispatchTeam(team.Id));

        var changes = world.CaptureStateChanges();
        Assert.True(world.FireService.ReleaseTeam(team.Id));

        Assert.Equal(RescueTeamStatus.Available, team.Status);
        Assert.All(team.Members, m => Assert.True(m.IsAvailable));

        var change = Assert.Single(changes);
        Assert.Equal(
            FireServiceChangeKind.TeamReturned,
            change.ChangeKind);
        Assert.Equal(team.Id, change.EntityId);
    }

    [Fact]
    public void ReleaseTeam_StationRemovedWhileDispatched_UnassignsTeam()
    {
        var world = TestWorld.Create();
        var station = world.AddStation();
        var team = world.AddTeam(station);

        Assert.True(world.FireService.TryDispatchTeam(team.Id));

        world.World.Events.Publish(
            new TownSystem.SharedLib.Events.BuildingRemoved(station.Id));

        Assert.True(world.FireService.ReleaseTeam(team.Id));
        Assert.Null(team.StationId);
    }

    [Fact]
    public void TryRemoveTeam_Unknown_ReturnsFalse()
    {
        var world = TestWorld.Create();

        Assert.False(world.FireService.TryRemoveTeam(EntityId.New()));
    }

    [Fact]
    public void TryRemoveTeam_Dispatched_ReturnsFalse()
    {
        var world = TestWorld.Create();
        var station = world.AddStation();
        var team = world.AddTeam(station);

        Assert.True(world.FireService.TryDispatchTeam(team.Id));
        Assert.False(world.FireService.TryRemoveTeam(team.Id));

        Assert.Single(world.FireService.Teams);
    }

    [Fact]
    public void TryRemoveTeam_Success_PublishesEvent()
    {
        var world = TestWorld.Create();
        var station = world.AddStation();
        var team = world.AddTeam(station);
        var changes = world.CaptureStateChanges();

        Assert.True(world.FireService.TryRemoveTeam(team.Id));

        Assert.Empty(world.FireService.Teams);
        Assert.Null(team.StationId);

        var change = Assert.Single(changes);
        Assert.Equal(
            FireServiceChangeKind.TeamRemoved,
            change.ChangeKind);
        Assert.Equal(team.Id, change.EntityId);
    }

    // --- Запросы ---

    [Fact]
    public void GetTeamsAtStation_Unknown_ReturnsEmpty()
    {
        var world = TestWorld.Create();

        Assert.Empty(
            world.FireService.GetTeamsAtStation(EntityId.New()));
    }

    [Fact]
    public void GetFirefightersAtStation_ReturnsMembers()
    {
        var world = TestWorld.Create();
        var station = world.AddStation();
        var team = world.AddTeam(station, memberCount: 2);

        var firefighters =
            world.FireService.GetFirefightersAtStation(station.Id);

        Assert.Equal(2, firefighters.Count);
        Assert.Equal(
            team.Members.Select(m => m.Id.Value).OrderBy(id => id),
            firefighters.Select(m => m.Id.Value).OrderBy(id => id));
        Assert.Empty(
            world.FireService.GetFirefightersAtStation(EntityId.New()));
    }

    [Fact]
    public void FindQueries_ReturnMatchOrNull()
    {
        var world = TestWorld.Create();
        var station = world.AddStation();
        var team = world.AddTeam(station);
        var firefighter = Assert.Single(team.Members);

        Assert.Equal(station, world.FireService.FindStation(station.Id));
        Assert.Equal(team, world.FireService.FindTeam(team.Id));
        Assert.Equal(
            firefighter,
            world.FireService.FindFirefighter(firefighter.Id));
        Assert.Equal(
            team,
            world.FireService.FindTeamForFirefighter(firefighter.Id));

        Assert.Null(world.FireService.FindStation(EntityId.New()));
        Assert.Null(world.FireService.FindTeam(EntityId.New()));
        Assert.Null(world.FireService.FindFirefighter(EntityId.New()));
        Assert.Null(
            world.FireService.FindTeamForFirefighter(EntityId.New()));
    }

    [Fact]
    public void StationsAndTeams_ReturnNewSnapshots()
    {
        var world = TestWorld.Create();
        var station = world.AddStation();
        world.AddTeam(station);

        Assert.NotSame(
            world.FireService.Stations,
            world.FireService.Stations);
        Assert.NotSame(
            world.FireService.Teams,
            world.FireService.Teams);
        Assert.Single(world.FireService.Stations);
        Assert.Single(world.FireService.Teams);
    }

    // --- Сводки ---

    [Fact]
    public void GetStationOverview_Unknown_ReturnsNull()
    {
        var world = TestWorld.Create();

        Assert.Null(
            world.FireService.GetStationOverview(EntityId.New()));
    }

    [Fact]
    public void GetStationOverview_WithTeam_ReturnsCounts()
    {
        var world = TestWorld.Create();
        var station = world.AddStation(capacity: 10);
        world.AddTeam(station, memberCount: 2);

        var overview =
            world.FireService.GetStationOverview(station.Id);

        Assert.NotNull(overview);
        Assert.Same(station, overview.Station);
        Assert.Equal(1, overview.TeamCount);
        Assert.Equal(2, overview.FirefighterCount);
        Assert.Equal(1, overview.AvailableTeamCount);
        Assert.Equal(2, overview.AvailableFirefighterCount);
        Assert.Equal(8, overview.FreeCapacity);
        Assert.True(overview.IsOperational);
    }

    [Fact]
    public void GetStationOverview_DispatchedTeam_NotAvailable()
    {
        var world = TestWorld.Create();
        var station = world.AddStation(capacity: 10);
        var team = world.AddTeam(station, memberCount: 2);

        Assert.True(world.FireService.TryDispatchTeam(team.Id));

        var overview =
            world.FireService.GetStationOverview(station.Id);

        Assert.NotNull(overview);
        Assert.Equal(2, overview.FirefighterCount);
        Assert.Equal(0, overview.AvailableTeamCount);
        Assert.Equal(0, overview.AvailableFirefighterCount);
        Assert.Equal(8, overview.FreeCapacity);
        Assert.True(overview.IsOperational);
    }

    [Fact]
    public void GetStationOverview_DamagedStation_NoAvailableResources()
    {
        var world = TestWorld.Create();
        var station = world.AddStation(capacity: 10);
        world.AddStation("Запасная");

        Assert.True(
            world.FireService.ApplyStationDamage(station.Id, 1));

        var overview =
            world.FireService.GetStationOverview(station.Id);

        Assert.NotNull(overview);
        Assert.Equal(0, overview.AvailableTeamCount);
        Assert.Equal(0, overview.AvailableFirefighterCount);
        Assert.False(overview.IsOperational);
    }

    [Fact]
    public void GetServiceOverview_EmptyWorld()
    {
        var world = TestWorld.Create();

        var overview = world.FireService.GetServiceOverview();

        Assert.Equal(0, overview.StationCount);
        Assert.Equal(0, overview.OperationalStationCount);
        Assert.Equal(0, overview.TeamCount);
        Assert.Equal(0, overview.AvailableTeamCount);
        Assert.Equal(0, overview.DispatchedTeamCount);
        Assert.Equal(0, overview.FirefighterCount);
        Assert.Equal(0, overview.OnDutyFirefighterCount);
        Assert.Equal(0, overview.AvailableFirefighterCount);
        Assert.Equal(0, overview.TotalCapacity);
        Assert.Equal(0, overview.OccupiedCapacity);
        Assert.Equal(0, overview.FreeCapacity);
    }

    [Fact]
    public void GetServiceOverview_WithDispatchedAndAvailableTeams()
    {
        var world = TestWorld.Create();
        var station = world.AddStation(capacity: 10);
        var dispatched = world.AddTeam(station, "Выездная", 2);
        world.AddTeam(station, "Резервная", 1);

        Assert.True(
            world.FireService.TryDispatchTeam(dispatched.Id));

        var overview = world.FireService.GetServiceOverview();

        Assert.Equal(1, overview.StationCount);
        Assert.Equal(1, overview.OperationalStationCount);
        Assert.Equal(2, overview.TeamCount);
        Assert.Equal(1, overview.AvailableTeamCount);
        Assert.Equal(1, overview.DispatchedTeamCount);
        Assert.Equal(3, overview.FirefighterCount);
        Assert.Equal(3, overview.OnDutyFirefighterCount);
        Assert.Equal(1, overview.AvailableFirefighterCount);
        Assert.Equal(10, overview.TotalCapacity);
        Assert.Equal(3, overview.OccupiedCapacity);
        Assert.Equal(7, overview.FreeCapacity);
    }

    [Fact]
    public void GetServiceOverview_DamagedStation_NotOperational()
    {
        var world = TestWorld.Create();
        var station = world.AddStation(capacity: 10);
        world.AddTeam(station);

        Assert.True(
            world.FireService.ApplyStationDamage(station.Id, 1));

        var overview = world.FireService.GetServiceOverview();

        Assert.Equal(1, overview.StationCount);
        Assert.Equal(0, overview.OperationalStationCount);
        Assert.Equal(0, overview.AvailableTeamCount);
        Assert.Equal(1, overview.TeamCount);
        Assert.Equal(10, overview.TotalCapacity);
        Assert.Equal(1, overview.OccupiedCapacity);
        Assert.Equal(9, overview.FreeCapacity);
    }

    private static FireStation CreateStation() =>
        new(
            "Пожарная станция",
            new Position(0, 0),
            new Footprint(2, 2),
            capacity: 10);
}
