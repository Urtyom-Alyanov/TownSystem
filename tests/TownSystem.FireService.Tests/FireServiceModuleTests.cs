using System.Text.Json.Nodes;

using TownSystem.FireService.Events;
using TownSystem.FireService.Models;
using TownSystem.FireService.Modules;
using TownSystem.SharedLib.Core;
using TownSystem.SharedLib.Emergencies;
using TownSystem.SharedLib.Events;
using TownSystem.SharedLib.Simulation;

namespace TownSystem.FireService.Tests;

public sealed class FireServiceModuleTests
{
    // --- Метаданные и защита от неподготовленного запуска ---

    [Fact]
    public void Module_ExposesMetadata()
    {
        var module = new FireServiceModule();

        Assert.Equal("Fire Service", module.Name);
        Assert.Equal(0, module.Order);
        Assert.Equal("fire-service", module.SaveKey);
    }

    [Fact]
    public void Initialize_NullWorld_Throws()
    {
        Assert.Throws<ArgumentNullException>(
            () => new FireServiceModule().Initialize(null!));
    }

    [Fact]
    public void OnWorldReady_BeforeInitialize_Throws()
    {
        Assert.Throws<InvalidOperationException>(
            () => new FireServiceModule().OnWorldReady());
    }

    [Fact]
    public void Save_BeforeInitialize_Throws()
    {
        Assert.Throws<InvalidOperationException>(
            () => new FireServiceModule().Save());
    }

    [Fact]
    public void Load_BeforeInitialize_Throws()
    {
        Assert.Throws<InvalidOperationException>(
            () => new FireServiceModule().Load(new JsonObject()));
    }

    [Fact]
    public void Load_NullState_Throws()
    {
        Assert.Throws<ArgumentNullException>(
            () => new FireServiceModule().Load(null!));
    }

    [Fact]
    public void UninitializedModule_ExposesEmptyDispatchState()
    {
        var module = new FireServiceModule();

        Assert.Empty(module.ActiveAssignments);
        Assert.Empty(module.PendingEmergencyIds);
        Assert.False(
            module.TryGetAssignedTeam(Guid.NewGuid(), out _));

        module.Tick(new TickContext(
            TimeSpan.FromSeconds(1),
            DateTime.UtcNow));
    }

    [Fact]
    public void WorldStart_WithoutBuildingRegistry_Throws()
    {
        var world = new World();
        world.RegisterModule(new EmergencyModule());
        world.RegisterModule(new FireServiceModule());

        Assert.Throws<InvalidOperationException>(
            () => world.Start());
    }

    // --- Распределение вызовов ---

    [Fact]
    public void EmergencyReported_Fire_DispatchesAvailableTeam()
    {
        var world = TestWorld.Create();
        var station = world.AddStation();
        var team = world.AddTeam(station);

        var incident = world.EmergencyService.Report(
            "Пожар в жилом доме",
            EmergencyKind.Fire,
            new Position(10, 10),
            3);

        Assert.Equal(RescueTeamStatus.Dispatched, team.Status);
        Assert.All(team.Members, m => Assert.False(m.IsAvailable));

        Assert.True(
            world.DispatchService.TryGetAssignedTeam(
                incident.Id.Value,
                out var teamId));
        Assert.Equal(team.Id, teamId);
        Assert.Empty(world.DispatchService.PendingEmergencyIds);
        Assert.Contains(
            incident.Id.Value,
            world.DispatchService.ActiveAssignments.Keys);
    }

    [Fact]
    public void EmergencyReported_SameEmergencyTwice_DoesNotDispatchSecondTeam()
    {
        var world = TestWorld.Create();
        var station = world.AddStation();
        var teamA = world.AddTeam(station, "Команда 1");
        var teamB = world.AddTeam(station, "Команда 2");

        var incident = world.EmergencyService.Report(
            "Пожар",
            EmergencyKind.Fire,
            new Position(10, 10),
            3);

        // Повторная публикация того же вызова игнорируется.
        world.World.Events.Publish(new EmergencyReported(
            incident.Id.Value,
            EmergencyKind.Fire,
            new Position(10, 10),
            3));

        var statuses = new[]
        {
            teamA.Status,
            teamB.Status
        };

        Assert.Contains(RescueTeamStatus.Dispatched, statuses);
        Assert.Contains(RescueTeamStatus.Available, statuses);
        Assert.Single(world.DispatchService.ActiveAssignments);
    }

    [Fact]
    public void EmergencyResolved_ReleasesDispatchedTeam()
    {
        var world = TestWorld.Create();
        var station = world.AddStation();
        var team = world.AddTeam(station);

        var incident = world.EmergencyService.Report(
            "Пожар",
            EmergencyKind.Fire,
            new Position(10, 10),
            3);

        Assert.Equal(RescueTeamStatus.Dispatched, team.Status);

        // Пожарная служба уже начала обработку происшествия.
        Assert.Equal(EmergencyStatus.InProgress, incident.Status);
        Assert.True(world.EmergencyService.Resolve(incident.Id));

        Assert.Equal(EmergencyStatus.Resolved, incident.Status);
        Assert.Equal(RescueTeamStatus.Available, team.Status);
        Assert.All(team.Members, m => Assert.True(m.IsAvailable));
        Assert.Empty(world.DispatchService.ActiveAssignments);
    }

    [Fact]
    public void EmergencyCancelled_ReleasesDispatchedTeam()
    {
        var world = TestWorld.Create();
        var station = world.AddStation();
        var team = world.AddTeam(station);

        var incident = world.EmergencyService.Report(
            "Пожар на складе",
            EmergencyKind.Fire,
            new Position(15, 12),
            2);

        Assert.Equal(RescueTeamStatus.Dispatched, team.Status);
        Assert.True(world.EmergencyService.Cancel(incident.Id));

        Assert.Equal(EmergencyStatus.Cancelled, incident.Status);
        Assert.Equal(RescueTeamStatus.Available, team.Status);
        Assert.All(team.Members, m => Assert.True(m.IsAvailable));
        Assert.Empty(world.DispatchService.ActiveAssignments);
    }

    [Fact]
    public void EmergencyReported_NonFire_DoesNotDispatchTeam()
    {
        var world = TestWorld.Create();
        var station = world.AddStation();
        var team = world.AddTeam(station);

        world.World.Events.Publish(new EmergencyReported(
            Guid.NewGuid(),
            EmergencyKind.Accident,
            new Position(10, 10),
            3));

        Assert.Equal(RescueTeamStatus.Available, team.Status);
        Assert.Empty(world.DispatchService.PendingEmergencyIds);
        Assert.Empty(world.DispatchService.ActiveAssignments);
    }

    [Fact]
    public void EmergencyReported_WithoutIncident_ReleasesTeamAndClearsQueue()
    {
        var world = TestWorld.Create();
        var station = world.AddStation();
        var team = world.AddTeam(station);
        var changes = world.CaptureStateChanges();

        // Вызов без происшествия в сервисе ЧС: команда
        // освобождается, вызов убирается из очереди.
        world.World.Events.Publish(new EmergencyReported(
            Guid.NewGuid(),
            EmergencyKind.Fire,
            new Position(10, 10),
            3));

        Assert.Equal(RescueTeamStatus.Available, team.Status);
        Assert.Empty(world.DispatchService.PendingEmergencyIds);
        Assert.Empty(world.DispatchService.ActiveAssignments);

        Assert.Contains(
            changes,
            c => c.ChangeKind ==
                FireServiceChangeKind.PendingEmergencyAdded);
        Assert.Contains(
            changes,
            c => c.ChangeKind == FireServiceChangeKind.TeamDispatched);
        Assert.Contains(
            changes,
            c => c.ChangeKind == FireServiceChangeKind.TeamReturned);
        Assert.Contains(
            changes,
            c => c.ChangeKind ==
                FireServiceChangeKind.PendingEmergencyRemoved);
    }

    [Fact]
    public void EmergencyReported_WithoutFreeTeam_StaysPending()
    {
        var world = TestWorld.Create();

        var incident = world.EmergencyService.Report(
            "Пожар",
            EmergencyKind.Fire,
            new Position(10, 10),
            3);

        Assert.Contains(
            incident.Id.Value,
            world.DispatchService.PendingEmergencyIds);
        Assert.Empty(world.DispatchService.ActiveAssignments);

        var station = world.AddStation();
        var team = world.AddTeam(station);

        // Такт симуляции распределяет отложенный вызов.
        world.World.Update(TimeSpan.FromSeconds(1));

        Assert.True(
            world.DispatchService.TryGetAssignedTeam(
                incident.Id.Value,
                out var teamId));
        Assert.Equal(team.Id, teamId);
        Assert.Equal(RescueTeamStatus.Dispatched, team.Status);
        Assert.Empty(world.DispatchService.PendingEmergencyIds);
    }

    [Fact]
    public void PendingEmergencies_DispatchedBySeverity()
    {
        var world = TestWorld.Create();

        var minor = world.EmergencyService.Report(
            "Небольшой пожар",
            EmergencyKind.Fire,
            new Position(1, 1),
            2);
        var critical = world.EmergencyService.Report(
            "Сильный пожар",
            EmergencyKind.Fire,
            new Position(2, 2),
            5);

        Assert.Equal(2, world.DispatchService.PendingEmergencyIds.Count);

        var station = world.AddStation();
        var team = world.AddTeam(station);
        world.World.Update(TimeSpan.FromSeconds(1));

        // Сначала отправляется более тяжёлый вызов.
        Assert.True(
            world.DispatchService.TryGetAssignedTeam(
                critical.Id.Value,
                out var teamId));
        Assert.Equal(team.Id, teamId);
        Assert.False(
            world.DispatchService.TryGetAssignedTeam(
                minor.Id.Value,
                out _));
        Assert.Contains(
            minor.Id.Value,
            world.DispatchService.PendingEmergencyIds);

        // После завершения тяжёлого вызова команда берёт лёгкий.
        Assert.True(world.EmergencyService.Resolve(critical.Id));

        Assert.True(
            world.DispatchService.TryGetAssignedTeam(
                minor.Id.Value,
                out teamId));
        Assert.Equal(team.Id, teamId);
        Assert.Empty(world.DispatchService.PendingEmergencyIds);
    }

    [Fact]
    public void EmergencyCancelled_WhilePending_RemovesFromQueue()
    {
        var world = TestWorld.Create();

        var incident = world.EmergencyService.Report(
            "Пожар",
            EmergencyKind.Fire,
            new Position(10, 10),
            3);

        Assert.Contains(
            incident.Id.Value,
            world.DispatchService.PendingEmergencyIds);

        Assert.True(world.EmergencyService.Cancel(incident.Id));

        Assert.Equal(EmergencyStatus.Cancelled, incident.Status);
        Assert.Empty(world.DispatchService.PendingEmergencyIds);
    }

    [Fact]
    public void EmergencyReported_DuplicatePending_NotQueuedTwice()
    {
        var world = TestWorld.Create();
        var emergencyId = Guid.NewGuid();

        var emergency = new EmergencyReported(
            emergencyId,
            EmergencyKind.Fire,
            new Position(10, 10),
            3);

        world.World.Events.Publish(emergency);
        world.World.Events.Publish(emergency);

        Assert.Single(world.DispatchService.PendingEmergencyIds);
        Assert.Contains(
            emergencyId,
            world.DispatchService.PendingEmergencyIds);
    }

    [Fact]
    public void BuildingRemoved_UnassignsStationAndTeam()
    {
        var world = TestWorld.Create();
        var station = world.AddStation();
        var team = world.AddTeam(station);
        var changes = world.CaptureStateChanges();

        world.World.Events.Publish(
            new BuildingRemoved(station.Id));

        Assert.Null(world.FireService.FindStation(station.Id));
        Assert.Null(team.StationId);
        Assert.Empty(world.FireService.Stations);

        Assert.Contains(
            changes,
            c => c.ChangeKind == FireServiceChangeKind.StationRemoved);
    }

    [Fact]
    public void TryRemoveStation_RemovesStationThroughEvent()
    {
        var world = TestWorld.Create();
        var station = world.AddStation();

        Assert.True(
            world.FireService.TryRemoveStation(station.Id));

        Assert.Null(world.FireService.FindStation(station.Id));
        Assert.False(
            world.FireService.TryRemoveStation(station.Id));
    }

    [Fact]
    public void DispatchService_ReturnsCopies()
    {
        var world = TestWorld.Create();
        var station = world.AddStation();
        var team = world.AddTeam(station);

        var first = world.EmergencyService.Report(
            "Пожар 1",
            EmergencyKind.Fire,
            new Position(10, 10),
            3);
        var second = world.EmergencyService.Report(
            "Пожар 2",
            EmergencyKind.Fire,
            new Position(20, 20),
            2);

        Assert.NotSame(
            world.DispatchService.ActiveAssignments,
            world.DispatchService.ActiveAssignments);
        Assert.NotSame(
            world.DispatchService.PendingEmergencyIds,
            world.DispatchService.PendingEmergencyIds);
        Assert.Single(world.DispatchService.ActiveAssignments);
        Assert.Single(world.DispatchService.PendingEmergencyIds);
        Assert.True(
            world.DispatchService.ActiveAssignments.ContainsKey(
                first.Id.Value));
        Assert.Equal(team.Id, world.DispatchService
            .ActiveAssignments.Values.Single());
        Assert.Contains(
            second.Id.Value,
            world.DispatchService.PendingEmergencyIds);
        Assert.False(
            world.DispatchService.ActiveAssignments.ContainsKey(
                second.Id.Value));
    }
}