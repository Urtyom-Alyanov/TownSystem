using TownSystem.Roads.Models;
using TownSystem.Roads.Services;
using TownSystem.SharedLib.Contracts;
using TownSystem.SharedLib.Core;

namespace TownSystem.Roads.Tests;

public sealed class TransportServiceTests
{
    [Fact]
    public void SpawnAndDispatchVehicle_MovesAlongRouteAndArrives()
    {
        RoadNetwork network = new();
        network.BuildLine(0, 0, 5, 0, RoadType.AsphaltRoad);

        TransportService transport = new(network);
        Vehicle car = transport.SpawnVehicle("Автобус №1", TransportMode.Bus, new Position(0.5, 0.5), baseSpeed: 10.0);

        Assert.Equal(VehicleStatus.Idle, car.Status);
        Assert.True(transport.TryDispatch(car.Id, new Position(5.5, 0.5)));
        Assert.Equal(VehicleStatus.Moving, car.Status);
        Assert.Equal(1, transport.ActiveVehicleCount);

        // За 15 минут (0.25 ч) при скорости 10 кл/ч проедет 2.5 клетки
        transport.UpdateAll(TimeSpan.FromMinutes(15));
        Assert.Equal(VehicleStatus.Moving, car.Status);
        Assert.Equal(3.0, car.Position.X, 3);
        Assert.Equal(2.5, car.DistanceTraveled, 3);

        // Ещё за 30 минут доедет до конца маршрута (5.5, 0.5)
        transport.UpdateAll(TimeSpan.FromMinutes(30));
        Assert.Equal(VehicleStatus.Arrived, car.Status);
        Assert.Equal(5.5, car.Position.X, 3);
        Assert.Equal(5.0, car.DistanceTraveled, 3);
        Assert.Equal(0, transport.ActiveVehicleCount);
    }

    [Fact]
    public void UpdateAll_BlocksVehicleWhenRoadAheadIsBlockedAndResumesWhenUnblocked()
    {
        RoadNetwork network = new();
        network.BuildLine(0, 0, 3, 0, RoadType.AsphaltRoad);

        TransportService transport = new(network);
        Vehicle car = transport.SpawnVehicle("Такси", TransportMode.Car, new Position(0.5, 0.5), baseSpeed: 10.0);
        Assert.True(transport.TryDispatch(car.Id, new Position(3.5, 0.5)));

        network.SetBlocked(1, 0, true);
        transport.UpdateAll(TimeSpan.FromMinutes(10));
        Assert.Equal(VehicleStatus.Blocked, car.Status);
        Assert.Equal(0.5, car.Position.X, 3);

        network.SetBlocked(1, 0, false);
        transport.UpdateAll(TimeSpan.FromMinutes(30));
        Assert.Equal(VehicleStatus.Arrived, car.Status);
    }

    [Fact]
    public void TryDispatch_ReturnsFalseWhenNoRouteOrUnknownVehicle()
    {
        RoadNetwork network = new();
        TransportService transport = new(network);
        Vehicle car = transport.SpawnVehicle("Авто", TransportMode.Car, new Position(0.5, 0.5));

        Assert.False(transport.TryDispatch(car.Id, new Position(5, 5)));
        Assert.False(transport.TryDispatch(EntityId.New(), new Position(5, 5)));
    }

    [Fact]
    public void StopAndRemoveVehicle_WorksCorrectly()
    {
        RoadNetwork network = new();
        network.BuildLine(0, 0, 3, 0, RoadType.AsphaltRoad);

        TransportService transport = new(network);
        Vehicle car = transport.SpawnVehicle("Курьер", TransportMode.Bicycle, new Position(0.5, 0.5));
        transport.TryDispatch(car.Id, new Position(3.5, 0.5));

        car.Stop();
        Assert.Equal(VehicleStatus.Idle, car.Status);
        Assert.Null(car.CurrentRoute);

        Assert.True(transport.RemoveVehicle(car.Id));
        Assert.Null(transport.GetVehicle(car.Id));
        Assert.Equal(0, transport.VehicleCount);
    }
}