using System.Text.Json.Nodes;

using TownSystem.Roads.Models;
using TownSystem.Roads.Services;
using TownSystem.SharedLib.Contracts;
using TownSystem.SharedLib.Core;
using TownSystem.SharedLib.Persistence;
using TownSystem.SharedLib.Simulation;

namespace TownSystem.Roads;

/// <summary>
/// Модуль дорожной сети, построения маршрутов и движения базового транспорта.
/// </summary>
public sealed class RoadsModule : ISimulationModule, ISaveable
{
    private IWorld? _world;

    public RoadsModule()
    {
        RoadNetwork = new RoadNetwork();
        Transport = new TransportService(RoadNetwork);
    }

    public string Name => "Roads";

    public string SaveKey => "roads";

    public int Order => -90;

    public RoadNetwork RoadNetwork { get; }

    public TransportService Transport { get; }

    public void Initialize(IWorld world)
    {
        _world = world ?? throw new ArgumentNullException(nameof(world));
        world.RegisterService<IRoadNetwork>(RoadNetwork);
        world.RegisterService(RoadNetwork);
        world.RegisterService(Transport);
    }

    public void OnWorldReady()
    {
        if (_world is not null && _world.TryGetService<IMapService>(out IMapService? map))
        {
            RoadNetwork.AttachMap(map);
        }
    }

    public void Tick(TickContext context) => Transport.UpdateAll(context.Delta);

    public JsonNode Save()
    {
        JsonArray roadsArray = [];
        foreach (RoadCell road in RoadNetwork.Roads)
        {
            roadsArray.Add(new JsonObject
            {
                ["x"] = road.X,
                ["y"] = road.Y,
                ["type"] = road.Type.ToString(),
                ["blocked"] = road.IsBlocked
            });
        }

        JsonArray vehiclesArray = [];
        foreach (Vehicle vehicle in Transport.Vehicles)
        {
            JsonObject vehicleObj = new()
            {
                ["id"] = vehicle.Id.Value.ToString(),
                ["name"] = vehicle.Name,
                ["mode"] = vehicle.Mode.ToString(),
                ["x"] = vehicle.Position.X,
                ["y"] = vehicle.Position.Y,
                ["speed"] = vehicle.BaseSpeed,
                ["status"] = vehicle.Status.ToString(),
                ["waypointIndex"] = vehicle.CurrentWaypointIndex,
                ["distanceTraveled"] = vehicle.DistanceTraveled
            };

            if (vehicle.CurrentRoute is { } route)
            {
                JsonArray pointsArray = [];
                foreach (Position pt in route.Points)
                {
                    pointsArray.Add(new JsonObject
                    {
                        ["x"] = pt.X,
                        ["y"] = pt.Y
                    });
                }

                vehicleObj["route"] = new JsonObject
                {
                    ["length"] = route.Length,
                    ["points"] = pointsArray
                };
            }

            vehiclesArray.Add(vehicleObj);
        }

        return new JsonObject
        {
            ["roads"] = roadsArray,
            ["vehicles"] = vehiclesArray
        };
    }

    public void Load(JsonNode state)
    {
        JsonObject root = state.AsObject();
        RoadNetwork.Clear();
        Transport.Clear();

        if (root["roads"] is JsonArray roadsArray)
        {
            foreach (JsonNode? item in roadsArray)
            {
                if (item is not JsonObject obj)
                {
                    continue;
                }

                uint x = obj["x"]!.GetValue<uint>();
                uint y = obj["y"]!.GetValue<uint>();
                RoadType type = Enum.Parse<RoadType>(obj["type"]!.GetValue<string>());
                bool blocked = obj["blocked"]?.GetValue<bool>() ?? false;

                if (RoadNetwork.TryBuildRoad(x, y, type) && blocked)
                {
                    RoadNetwork.SetBlocked(x, y, true);
                }
            }
        }

        if (root["vehicles"] is JsonArray vehiclesArray)
        {
            foreach (JsonNode? item in vehiclesArray)
            {
                if (item is not JsonObject obj)
                {
                    continue;
                }

                EntityId id = new(Guid.Parse(obj["id"]!.GetValue<string>()));
                string name = obj["name"]!.GetValue<string>();
                TransportMode mode = Enum.Parse<TransportMode>(obj["mode"]!.GetValue<string>());
                Position pos = new(obj["x"]!.GetValue<double>(), obj["y"]!.GetValue<double>());
                double speed = obj["speed"]!.GetValue<double>();
                VehicleStatus status = Enum.Parse<VehicleStatus>(obj["status"]!.GetValue<string>());
                int waypointIndex = obj["waypointIndex"]?.GetValue<int>() ?? 0;
                double distanceTraveled = obj["distanceTraveled"]?.GetValue<double>() ?? 0;

                Route? route = null;
                if (obj["route"] is JsonObject routeObj && routeObj["points"] is JsonArray pointsArray)
                {
                    List<Position> points = [];
                    foreach (JsonNode? ptNode in pointsArray)
                    {
                        if (ptNode is JsonObject ptObj)
                        {
                            points.Add(new Position(ptObj["x"]!.GetValue<double>(), ptObj["y"]!.GetValue<double>()));
                        }
                    }

                    double length = routeObj["length"]?.GetValue<double>() ?? 0;
                    if (points.Count > 0)
                    {
                        route = new Route(points, length);
                    }
                }

                Vehicle vehicle = new(name, mode, pos, speed, id);
                vehicle.RestoreState(status, route, waypointIndex, distanceTraveled);
                Transport.AddRestoredVehicle(vehicle);
            }
        }
    }
}