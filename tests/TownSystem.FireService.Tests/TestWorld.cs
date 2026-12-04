using TownSystem.FireService.Development;
using TownSystem.FireService.Events;
using TownSystem.FireService.Models;
using TownSystem.FireService.Modules;
using TownSystem.FireService.Services;
using TownSystem.SharedLib.Contracts;
using TownSystem.SharedLib.Core;
using TownSystem.SharedLib.Emergencies;
using TownSystem.SharedLib.Simulation;

namespace TownSystem.FireService.Tests;

/// <summary>
/// Общий мир для тестов пожарной службы: реестр зданий, ЧС и пожарный модуль.
/// </summary>
internal sealed class TestWorld
{
    private TestWorld(
        World world,
        FireServiceModule module,
        IEmergencyManagementService emergencyService,
        IFireServiceManagementService fireService,
        IBuildingRegistry buildingRegistry)
    {
        World = world;
        Module = module;
        EmergencyService = emergencyService;
        FireService = fireService;
        BuildingRegistry = buildingRegistry;
    }

    public World World { get; }

    public FireServiceModule Module { get; }

    public IEmergencyManagementService EmergencyService { get; }

    public IFireServiceManagementService FireService { get; }

    public IBuildingRegistry BuildingRegistry { get; }

    public IFireServiceDispatchService DispatchService =>
        World.GetService<IFireServiceDispatchService>();

    public static TestWorld Create()
    {
        var world = new World();

        world.RegisterModule(new TemporaryBuildingRegistryModule());
        world.RegisterModule(new EmergencyModule());

        var module = new FireServiceModule();
        world.RegisterModule(module);

        world.Start();

        return new TestWorld(
            world,
            module,
            world.GetService<IEmergencyManagementService>(),
            world.GetService<IFireServiceManagementService>(),
            world.GetService<IBuildingRegistry>());
    }

    public FireStation AddStation(
        string name = "Пожарная станция",
        Position? position = null,
        uint capacity = 10,
        double wear = 0)
    {
        var station = new FireStation(
            name,
            position ?? new Position(0, 0),
            new Footprint(2, 2),
            capacity,
            wear: wear);

        Assert.True(FireService.TryRegisterStation(station));
        return station;
    }

    public RescueTeam AddTeam(
        FireStation station,
        string name = "Команда",
        int memberCount = 1,
        bool onDuty = true)
    {
        var team = CreateTeam(name, memberCount, onDuty);
        Assert.True(FireService.TryAssignTeam(station.Id, team));
        return team;
    }

    public static RescueTeam CreateTeam(
        string name = "Команда",
        int memberCount = 1,
        bool onDuty = true,
        EntityId? id = null)
    {
        var members = Enumerable.Range(0, memberCount)
            .Select(i => new Firefighter(
                $"{name} {i + 1}",
                isOnDuty: onDuty))
            .ToArray();

        return new RescueTeam(name, members, id);
    }

    public List<FireServiceStateChanged> CaptureStateChanges()
    {
        var changes = new List<FireServiceStateChanged>();
        World.Events.Subscribe<FireServiceStateChanged>(changes.Add);
        return changes;
    }
}
