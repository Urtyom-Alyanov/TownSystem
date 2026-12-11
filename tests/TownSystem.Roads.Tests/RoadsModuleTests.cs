using TownSystem.Roads.Models;
using TownSystem.SharedLib.Contracts;
using TownSystem.SharedLib.Core;
using TownSystem.SharedLib.Persistence;
using TownSystem.SharedLib.Simulation;

namespace TownSystem.Roads.Tests;

public sealed class RoadsModuleTests
{
    [Fact]
    public void Initialize_RegistersRoadNetworkAndAdvancesVehiclesOnTick()
    {
        World world = new();
        RoadsModule module = new();
        world.RegisterModule(module);
        world.Start();

        IRoadNetwork roadNetwork = world.GetService<IRoadNetwork>();
        Assert.Same(module.RoadNetwork, roadNetwork);
        Assert.Equal(-90, module.Order);

        module.RoadNetwork.BuildLine(0, 0, 4, 0, RoadType.AsphaltRoad);
        Vehicle car = module.Transport.SpawnVehicle("Авто 1", TransportMode.Car, new Position(0.5, 0.5), baseSpeed: 60.0);
        Assert.True(module.Transport.TryDispatch(car.Id, new Position(4.5, 0.5)));

        // Clock.Speed = 60 => 1 минута реального времени = 1 игровой час => 60 клеток
        world.Update(TimeSpan.FromMinutes(1));
        Assert.Equal(VehicleStatus.Arrived, car.Status);
    }

    [Fact]
    public void SaveAndLoad_PreservesRoadsAndMovingVehicles()
    {
        World world1 = new();
        RoadsModule module1 = new();
        world1.RegisterModule(module1);
        world1.Start();

        module1.RoadNetwork.BuildLine(0, 0, 5, 0, RoadType.Highway);
        module1.RoadNetwork.SetBlocked(5, 0, true);
        Vehicle car = module1.Transport.SpawnVehicle("Грузовик", TransportMode.Car, new Position(0.5, 0.5), baseSpeed: 10.0);
        module1.RoadNetwork.SetBlocked(5, 0, false);
        Assert.True(module1.Transport.TryDispatch(car.Id, new Position(5.5, 0.5)));
        module1.Transport.UpdateAll(TimeSpan.FromMinutes(6)); // сдвинулся на часть пути
        module1.RoadNetwork.SetBlocked(5, 0, true);

        string json = SaveService.SaveToJson(world1);

        World world2 = new();
        RoadsModule module2 = new();
        world2.RegisterModule(module2);
        world2.Start();

        SaveService.LoadFromJson(world2, json);

        Assert.Equal(6, module2.RoadNetwork.RoadCount);
        Assert.True(module2.RoadNetwork.GetRoad(5, 0)?.IsBlocked);
        Assert.Equal(RoadType.Highway, module2.RoadNetwork.GetRoad(2, 0)?.Type);

        Vehicle? restored = module2.Transport.GetVehicle(car.Id);
        Assert.NotNull(restored);
        Assert.Equal("Грузовик", restored.Name);
        Assert.Equal(VehicleStatus.Moving, restored.Status);
        Assert.Equal(car.Position.X, restored.Position.X, 4);
        Assert.Equal(car.DistanceTraveled, restored.DistanceTraveled, 4);
        Assert.NotNull(restored.CurrentRoute);
    }
}