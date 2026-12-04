using System.Text.Json.Nodes;

using TownSystem.FireService.Events;
using TownSystem.FireService.Models;
using TownSystem.SharedLib.Core;
using TownSystem.SharedLib.Emergencies;
using TownSystem.SharedLib.Events;
using TownSystem.SharedLib.Persistence;

namespace TownSystem.FireService.Tests;

public sealed class FireServiceSaveLoadTests
{
    // --- Полный цикл сохранения и загрузки ---

    [Fact]
    public void SaveLoad_RoundTrip_RestoresState()
    {
        var source = TestWorld.Create();
        var station = source.AddStation(
            "Главная",
            new Position(5, 5),
            capacity: 10,
            wear: 0.25);
        var team = source.AddTeam(
            station,
            "Команда 1",
            memberCount: 2);

        var dispatched = source.EmergencyService.Report(
            "Пожар 1",
            EmergencyKind.Fire,
            new Position(10, 10),
            4);
        var queued = source.EmergencyService.Report(
            "Пожар 2",
            EmergencyKind.Fire,
            new Position(20, 20),
            2,
            subjectId: station.Id);

        var json = SaveService.SaveToJson(source.World);

        var target = TestWorld.Create();
        var changes = target.CaptureStateChanges();
        SaveService.LoadFromJson(target.World, json);

        var restoredStation =
            Assert.Single(target.FireService.Stations);
        Assert.Equal(station.Id, restoredStation.Id);
        Assert.Equal("Главная", restoredStation.Name);
        Assert.Equal(new Position(5, 5), restoredStation.Position);
        Assert.Equal(10u, restoredStation.Capacity);
        Assert.Equal(0.25, restoredStation.Wear);
        Assert.Same(
            restoredStation,
            target.BuildingRegistry.Find(station.Id));

        var restoredTeam = Assert.Single(target.FireService.Teams);
        Assert.Equal(team.Id, restoredTeam.Id);
        Assert.Equal(station.Id, restoredTeam.StationId);
        Assert.Equal(
            RescueTeamStatus.Dispatched,
            restoredTeam.Status);
        Assert.Equal(2, restoredTeam.Members.Count);

        Assert.True(
            target.DispatchService.TryGetAssignedTeam(
                dispatched.Id.Value,
                out var assignedTeamId));
        Assert.Equal(team.Id, assignedTeamId);
        Assert.Contains(
            queued.Id.Value,
            target.DispatchService.PendingEmergencyIds);

        Assert.Contains(
            changes,
            c => c.ChangeKind == FireServiceChangeKind.StateRestored);
    }

    [Fact]
    public void Load_ReplacesExistingState()
    {
        var source = TestWorld.Create();
        var newStation = source.AddStation("Новая");
        source.AddTeam(newStation);

        var target = TestWorld.Create();
        var oldStation = target.AddStation("Старая");
        target.AddTeam(oldStation);

        SaveService.LoadFromJson(
            target.World,
            SaveService.SaveToJson(source.World));

        var restored = Assert.Single(target.FireService.Stations);
        Assert.Equal("Новая", restored.Name);
        Assert.Single(target.FireService.Teams);
        Assert.Null(target.BuildingRegistry.Find(oldStation.Id));
        Assert.Same(
            restored,
            target.BuildingRegistry.Find(restored.Id));
    }

    [Fact]
    public void Load_TeamWithoutStation_RestoresUnassigned()
    {
        var world = TestWorld.Create();
        var node = SaveStateBuilder.CreateValid();

        node["teams"]!.AsArray().Add(SaveStateBuilder.Team(
            Guid.NewGuid().ToString("D"),
            new[] { SaveStateBuilder.Member(Guid.NewGuid().ToString("D")) }));

        world.Module.Load(node);

        var team = Assert.Single(world.FireService.Teams);
        Assert.Null(team.StationId);
        Assert.False(world.FireService.TryDispatchTeam(team.Id));
    }

    [Fact]
    public void Load_PendingEmergencyWithSubject_RestoresQueue()
    {
        var world = TestWorld.Create();
        var node = SaveStateBuilder.CreateValid();

        var subjectId = EntityId.New();
        node["pendingEmergencies"]!.AsArray().Add(
            SaveStateBuilder.Pending(
                Guid.NewGuid().ToString("D"),
                severity: 5,
                subjectId: subjectId.Value.ToString("D"),
                order: 3));
        node["nextEmergencyOrder"] = 4L;

        world.Module.Load(node);

        Assert.Single(world.DispatchService.PendingEmergencyIds);
        Assert.Equal(
            4,
            ((JsonObject)world.Module.Save())["nextEmergencyOrder"]!
                .GetValue<long>());
    }

    // --- Ошибки разбора сохранения ---

    [Theory]
    [InlineData("stations")]
    [InlineData("teams")]
    [InlineData("activeAssignments")]
    [InlineData("pendingEmergencies")]
    [InlineData("nextEmergencyOrder")]
    public void Load_MissingRequiredProperty_Throws(string property)
    {
        var world = TestWorld.Create();
        var node = SaveStateBuilder.CreateValid();
        node.Remove(property);

        Assert.Throws<InvalidDataException>(
            () => world.Module.Load(node));
    }

    [Fact]
    public void Load_NullStationRecord_Throws()
    {
        var world = TestWorld.Create();
        var node = SaveStateBuilder.CreateValid();
        node["stations"]!.AsArray().Add(null);

        Assert.Throws<InvalidDataException>(
            () => world.Module.Load(node));
    }

    [Fact]
    public void Load_StationWithoutName_Throws()
    {
        var world = TestWorld.Create();
        var node = SaveStateBuilder.CreateValid();
        var station = SaveStateBuilder.Station(Guid.NewGuid().ToString("D"));
        station.Remove("name");
        node["stations"]!.AsArray().Add(station);

        Assert.Throws<InvalidDataException>(
            () => world.Module.Load(node));
    }

    [Fact]
    public void Load_DuplicateStationId_Throws()
    {
        var world = TestWorld.Create();
        var node = SaveStateBuilder.CreateValid();
        var stationId = Guid.NewGuid().ToString("D");

        node["stations"]!.AsArray().Add(
            SaveStateBuilder.Station(stationId, "А"));
        node["stations"]!.AsArray().Add(
            SaveStateBuilder.Station(stationId, "Б"));

        Assert.Throws<InvalidDataException>(
            () => world.Module.Load(node));
    }

    [Fact]
    public void Load_NullTeamRecord_Throws()
    {
        var world = TestWorld.Create();
        var node = SaveStateBuilder.CreateValid();
        node["teams"]!.AsArray().Add(null);

        Assert.Throws<InvalidDataException>(
            () => world.Module.Load(node));
    }

    [Fact]
    public void Load_TeamWithoutMembers_Throws()
    {
        var world = TestWorld.Create();
        var node = SaveStateBuilder.CreateValid();
        var team = SaveStateBuilder.Team(Guid.NewGuid().ToString("D"));
        team.Remove("members");
        node["teams"]!.AsArray().Add(team);

        Assert.Throws<InvalidDataException>(
            () => world.Module.Load(node));
    }

    [Fact]
    public void Load_NullMemberRecord_Throws()
    {
        var world = TestWorld.Create();
        var node = SaveStateBuilder.CreateValid();
        var team = SaveStateBuilder.Team(Guid.NewGuid().ToString("D"));
        team["members"] = new JsonArray(new JsonNode?[] { null });
        node["teams"]!.AsArray().Add(team);

        Assert.Throws<InvalidDataException>(
            () => world.Module.Load(node));
    }

    [Fact]
    public void Load_InvalidFirefighterRank_Throws()
    {
        var world = TestWorld.Create();
        var node = SaveStateBuilder.CreateValid();
        var team = SaveStateBuilder.Team(
            Guid.NewGuid().ToString("D"),
            new[]
            {
                SaveStateBuilder.Member(
                    Guid.NewGuid().ToString("D"),
                    rank: "Superhero")
            });
        node["teams"]!.AsArray().Add(team);

        Assert.Throws<InvalidDataException>(
            () => world.Module.Load(node));
    }

    [Fact]
    public void Load_InvalidTeamStatus_Throws()
    {
        var world = TestWorld.Create();
        var node = SaveStateBuilder.CreateValid();
        var team = SaveStateBuilder.Team(
            Guid.NewGuid().ToString("D"),
            new[] { SaveStateBuilder.Member(Guid.NewGuid().ToString("D")) },
            status: "Flying");
        node["teams"]!.AsArray().Add(team);

        Assert.Throws<InvalidDataException>(
            () => world.Module.Load(node));
    }

    [Fact]
    public void Load_DuplicateTeamId_Throws()
    {
        var world = TestWorld.Create();
        var node = SaveStateBuilder.CreateValid();
        var teamId = Guid.NewGuid().ToString("D");

        node["teams"]!.AsArray().Add(SaveStateBuilder.Team(
            teamId,
            new[] { SaveStateBuilder.Member(Guid.NewGuid().ToString("D")) },
            name: "А"));
        node["teams"]!.AsArray().Add(SaveStateBuilder.Team(
            teamId,
            new[] { SaveStateBuilder.Member(Guid.NewGuid().ToString("D")) },
            name: "Б"));

        Assert.Throws<InvalidDataException>(
            () => world.Module.Load(node));
    }

    [Fact]
    public void Load_FirefighterInTwoTeams_Throws()
    {
        var world = TestWorld.Create();
        var node = SaveStateBuilder.CreateValid();
        var memberId = Guid.NewGuid().ToString("D");

        node["teams"]!.AsArray().Add(SaveStateBuilder.Team(
            Guid.NewGuid().ToString("D"),
            new[] { SaveStateBuilder.Member(memberId) },
            name: "А"));
        node["teams"]!.AsArray().Add(SaveStateBuilder.Team(
            Guid.NewGuid().ToString("D"),
            new[] { SaveStateBuilder.Member(memberId) },
            name: "Б"));

        Assert.Throws<InvalidDataException>(
            () => world.Module.Load(node));
    }

    [Fact]
    public void Load_NullAssignmentRecord_Throws()
    {
        var world = TestWorld.Create();
        var node = SaveStateBuilder.CreateValid();
        node["activeAssignments"]!.AsArray().Add(null);

        Assert.Throws<InvalidDataException>(
            () => world.Module.Load(node));
    }

    [Fact]
    public void Load_AssignmentForAvailableTeam_Throws()
    {
        var world = TestWorld.Create();
        var node = SaveStateBuilder.CreateValid();
        var teamId = Guid.NewGuid().ToString("D");

        node["teams"]!.AsArray().Add(SaveStateBuilder.Team(
            teamId,
            new[] { SaveStateBuilder.Member(Guid.NewGuid().ToString("D")) }));
        node["activeAssignments"]!.AsArray().Add(
            SaveStateBuilder.Assignment(
                Guid.NewGuid().ToString("D"),
                teamId));

        Assert.Throws<InvalidDataException>(
            () => world.Module.Load(node));
    }

    [Fact]
    public void Load_DuplicateAssignment_Throws()
    {
        var world = TestWorld.Create();
        var node = SaveStateBuilder.CreateValid();
        var teamId = Guid.NewGuid().ToString("D");

        node["teams"]!.AsArray().Add(SaveStateBuilder.Team(
            teamId,
            new[] { SaveStateBuilder.Member(Guid.NewGuid().ToString("D")) },
            status: "Dispatched"));
        node["activeAssignments"]!.AsArray().Add(
            SaveStateBuilder.Assignment(
                Guid.NewGuid().ToString("D"),
                teamId));
        node["activeAssignments"]!.AsArray().Add(
            SaveStateBuilder.Assignment(
                Guid.NewGuid().ToString("D"),
                teamId));

        Assert.Throws<InvalidDataException>(
            () => world.Module.Load(node));
    }

    [Fact]
    public void Load_DispatchedTeamWithoutAssignment_Throws()
    {
        var world = TestWorld.Create();
        var node = SaveStateBuilder.CreateValid();

        node["teams"]!.AsArray().Add(SaveStateBuilder.Team(
            Guid.NewGuid().ToString("D"),
            new[] { SaveStateBuilder.Member(Guid.NewGuid().ToString("D")) },
            status: "Dispatched"));

        Assert.Throws<InvalidDataException>(
            () => world.Module.Load(node));
    }

    [Fact]
    public void Load_NullPendingRecord_Throws()
    {
        var world = TestWorld.Create();
        var node = SaveStateBuilder.CreateValid();
        node["pendingEmergencies"]!.AsArray().Add(null);

        Assert.Throws<InvalidDataException>(
            () => world.Module.Load(node));
    }

    [Fact]
    public void Load_DuplicatePendingId_Throws()
    {
        var world = TestWorld.Create();
        var node = SaveStateBuilder.CreateValid();
        var emergencyId = Guid.NewGuid().ToString("D");

        node["pendingEmergencies"]!.AsArray().Add(
            SaveStateBuilder.Pending(emergencyId, order: 0));
        node["pendingEmergencies"]!.AsArray().Add(
            SaveStateBuilder.Pending(emergencyId, order: 1));

        Assert.Throws<InvalidDataException>(
            () => world.Module.Load(node));
    }

    [Fact]
    public void Load_PendingAlsoActive_Throws()
    {
        var world = TestWorld.Create();
        var node = SaveStateBuilder.CreateValid();
        var teamId = Guid.NewGuid().ToString("D");
        var emergencyId = Guid.NewGuid().ToString("D");

        node["teams"]!.AsArray().Add(SaveStateBuilder.Team(
            teamId,
            new[] { SaveStateBuilder.Member(Guid.NewGuid().ToString("D")) },
            status: "Dispatched"));
        node["activeAssignments"]!.AsArray().Add(
            SaveStateBuilder.Assignment(emergencyId, teamId));
        node["pendingEmergencies"]!.AsArray().Add(
            SaveStateBuilder.Pending(emergencyId));

        Assert.Throws<InvalidDataException>(
            () => world.Module.Load(node));
    }

    [Fact]
    public void Load_PendingNonFireKind_Throws()
    {
        var world = TestWorld.Create();
        var node = SaveStateBuilder.CreateValid();

        node["pendingEmergencies"]!.AsArray().Add(
            SaveStateBuilder.Pending(
                Guid.NewGuid().ToString("D"),
                kind: "Accident"));

        Assert.Throws<InvalidDataException>(
            () => world.Module.Load(node));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(6)]
    public void Load_PendingInvalidSeverity_Throws(int severity)
    {
        var world = TestWorld.Create();
        var node = SaveStateBuilder.CreateValid();

        node["pendingEmergencies"]!.AsArray().Add(
            SaveStateBuilder.Pending(
                Guid.NewGuid().ToString("D"),
                severity: severity));

        Assert.Throws<InvalidDataException>(
            () => world.Module.Load(node));
    }

    [Fact]
    public void Load_PendingNegativeOrder_Throws()
    {
        var world = TestWorld.Create();
        var node = SaveStateBuilder.CreateValid();

        node["pendingEmergencies"]!.AsArray().Add(
            SaveStateBuilder.Pending(
                Guid.NewGuid().ToString("D"),
                order: -1));

        Assert.Throws<InvalidDataException>(
            () => world.Module.Load(node));
    }

    [Fact]
    public void Load_DuplicatePendingOrder_Throws()
    {
        var world = TestWorld.Create();
        var node = SaveStateBuilder.CreateValid();

        node["pendingEmergencies"]!.AsArray().Add(
            SaveStateBuilder.Pending(
                Guid.NewGuid().ToString("D"),
                order: 0));
        node["pendingEmergencies"]!.AsArray().Add(
            SaveStateBuilder.Pending(
                Guid.NewGuid().ToString("D"),
                order: 0));

        Assert.Throws<InvalidDataException>(
            () => world.Module.Load(node));
    }

    [Fact]
    public void Load_NextOrderTooSmall_Throws()
    {
        var world = TestWorld.Create();
        var node = SaveStateBuilder.CreateValid();

        node["pendingEmergencies"]!.AsArray().Add(
            SaveStateBuilder.Pending(
                Guid.NewGuid().ToString("D"),
                order: 5));
        node["nextEmergencyOrder"] = 3L;

        Assert.Throws<InvalidDataException>(
            () => world.Module.Load(node));
    }

    // --- Ошибки восстановления состояния службы ---

    [Fact]
    public void Load_TeamBoundToMissingStation_Throws()
    {
        var world = TestWorld.Create();
        var node = SaveStateBuilder.CreateValid();

        node["teams"]!.AsArray().Add(SaveStateBuilder.Team(
            Guid.NewGuid().ToString("D"),
            new[] { SaveStateBuilder.Member(Guid.NewGuid().ToString("D")) },
            stationId: Guid.NewGuid().ToString("D")));

        Assert.Throws<InvalidDataException>(
            () => world.Module.Load(node));
    }

    [Fact]
    public void Load_DispatchedTeamWithoutStation_Throws()
    {
        var world = TestWorld.Create();
        var node = SaveStateBuilder.CreateValid();
        var teamId = Guid.NewGuid().ToString("D");
        var emergencyId = Guid.NewGuid().ToString("D");

        node["teams"]!.AsArray().Add(SaveStateBuilder.Team(
            teamId,
            new[] { SaveStateBuilder.Member(Guid.NewGuid().ToString("D")) },
            stationId: null,
            status: "Dispatched"));
        node["activeAssignments"]!.AsArray().Add(
            SaveStateBuilder.Assignment(emergencyId, teamId));

        Assert.Throws<InvalidDataException>(
            () => world.Module.Load(node));
    }

    [Fact]
    public void Load_StationCapacityExceeded_Throws()
    {
        var world = TestWorld.Create();
        var node = SaveStateBuilder.CreateValid();
        var stationId = Guid.NewGuid().ToString("D");

        node["stations"]!.AsArray().Add(
            SaveStateBuilder.Station(stationId, capacity: 1));
        node["teams"]!.AsArray().Add(SaveStateBuilder.Team(
            Guid.NewGuid().ToString("D"),
            new[]
            {
                SaveStateBuilder.Member(Guid.NewGuid().ToString("D")),
                SaveStateBuilder.Member(Guid.NewGuid().ToString("D"))
            },
            stationId: stationId));

        Assert.Throws<InvalidDataException>(
            () => world.Module.Load(node));
    }

    [Fact]
    public void Load_DispatchedTeamWithOffDutyMember_Throws()
    {
        var world = TestWorld.Create();
        var node = SaveStateBuilder.CreateValid();
        var teamId = Guid.NewGuid().ToString("D");
        var emergencyId = Guid.NewGuid().ToString("D");

        node["teams"]!.AsArray().Add(SaveStateBuilder.Team(
            teamId,
            new[]
            {
                SaveStateBuilder.Member(
                    Guid.NewGuid().ToString("D"),
                    isOnDuty: false)
            },
            status: "Dispatched"));
        node["activeAssignments"]!.AsArray().Add(
            SaveStateBuilder.Assignment(emergencyId, teamId));

        Assert.Throws<InvalidDataException>(
            () => world.Module.Load(node));
    }

    [Fact]
    public void Load_RegistryRejectsStation_Throws()
    {
        var world = TestWorld.Create();
        var stationId = EntityId.New();

        // Здание уже занимает идентификатор в реестре,
        // но не зарегистрировано в пожарной службе.
        Assert.True(world.BuildingRegistry.TryAdd(
            new TownSystem.FireService.Models.FireStation(
                "Чужое здание",
                new Position(0, 0),
                new Footprint(2, 2),
                capacity: 1,
                id: stationId)));

        var node = SaveStateBuilder.CreateValid();
        node["stations"]!.AsArray().Add(
            SaveStateBuilder.Station(stationId.Value.ToString("D")));

        Assert.Throws<InvalidDataException>(
            () => world.Module.Load(node));
    }
}
