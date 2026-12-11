using TownSystem.Roads.Models;
using TownSystem.SharedLib.Contracts;
using TownSystem.SharedLib.Core;

namespace TownSystem.Roads.Services;

/// <summary>
/// Управляет дорожной сетью города и строит маршруты по алгоритму A*.
/// </summary>
public sealed class RoadNetwork : IRoadNetwork
{
    private const double MaxSpeedMultiplier = 1.8;

    private static readonly (int Dx, int Dy)[] CardinalDirections =
    [
        (1, 0),
        (-1, 0),
        (0, 1),
        (0, -1)
    ];

    private readonly Dictionary<(uint X, uint Y), RoadCell> _roads = [];
    private IMapService? _mapService;

    public IReadOnlyCollection<RoadCell> Roads => _roads.Values;

    public int RoadCount => _roads.Count;

    /// <summary>
    /// Привязывает сервис карты для проверки границ и занятости клеток.
    /// </summary>
    public void AttachMap(IMapService? mapService) => _mapService = mapService;

    /// <summary>
    /// Возвращает дорожную клетку по координатам или null.
    /// </summary>
    public RoadCell? GetRoad(uint x, uint y) => _roads.GetValueOrDefault((x, y));

    /// <summary>
    /// Проверяет, есть ли дорога в указанной клетке.
    /// </summary>
    public bool HasRoad(uint x, uint y) => _roads.ContainsKey((x, y));

    /// <summary>
    /// Строит дорожную клетку (или обновляет тип существующей).
    /// </summary>
    public bool TryBuildRoad(uint x, uint y, RoadType type)
    {
        if (_roads.TryGetValue((x, y), out RoadCell? existing))
        {
            existing.Type = type;
            return true;
        }

        if (_mapService is not null)
        {
            if (!_mapService.InBounds(x, y))
            {
                return false;
            }

            PlacementKind kind = type == RoadType.Bridge && _mapService.GetTerrain(x, y) == TerrainType.Water
                ? PlacementKind.WaterInfrastructure
                : PlacementKind.LandInfrastructure;

            if (!_mapService.TryOccupyArea(x, y, 1, 1, kind))
            {
                return false;
            }
        }

        _roads[(x, y)] = new RoadCell(x, y, type);
        return true;
    }

    /// <summary>
    /// Строит Г-образную или прямую линию дороги от (x1, y1) до (x2, y2).
    /// Возвращает количество успешно построенных/обновлённых клеток.
    /// </summary>
    public int BuildLine(uint x1, uint y1, uint x2, uint y2, RoadType type)
    {
        int built = 0;
        long x = x1;
        long y = y1;
        int stepX = x2 >= x1 ? 1 : -1;
        int stepY = y2 >= y1 ? 1 : -1;

        while (true)
        {
            if (TryBuildRoad((uint)x, (uint)y, type))
            {
                built++;
            }

            if (x == x2)
            {
                break;
            }

            x += stepX;
        }

        while (y != y2)
        {
            y += stepY;
            if (TryBuildRoad((uint)x, (uint)y, type))
            {
                built++;
            }
        }

        return built;
    }

    /// <summary>
    /// Разбирает дорогу в клетке и освобождает её на карте.
    /// </summary>
    public bool RemoveRoad(uint x, uint y)
    {
        if (!_roads.Remove((x, y)))
        {
            return false;
        }

        if (_mapService is not null && _mapService.InBounds(x, y))
        {
            _mapService.ReleaseArea(x, y, 1, 1);
        }

        return true;
    }

    /// <summary>
    /// Перекрывает или открывает участок дороги.
    /// </summary>
    public bool SetBlocked(uint x, uint y, bool isBlocked)
    {
        if (!_roads.TryGetValue((x, y), out RoadCell? road))
        {
            return false;
        }

        road.IsBlocked = isBlocked;
        return true;
    }

    /// <summary>
    /// Удаляет все дороги и освобождает занятые ими клетки на карте.
    /// </summary>
    public void Clear()
    {
        if (_mapService is not null)
        {
            foreach ((uint x, uint y) in _roads.Keys)
            {
                if (_mapService.InBounds(x, y))
                {
                    _mapService.ReleaseArea(x, y, 1, 1);
                }
            }
        }

        _roads.Clear();
    }

    /// <inheritdoc />
    public Route? FindRoute(Position from, Position to, TransportMode mode)
    {
        if (!from.TryToCell(out uint startX, out uint startY) || !to.TryToCell(out uint goalX, out uint goalY))
        {
            return null;
        }

        if (_mapService is not null && (!_mapService.InBounds(startX, startY) || !_mapService.InBounds(goalX, goalY)))
        {
            return null;
        }

        if (mode == TransportMode.Air)
        {
            Position startPos = new(startX + 0.5, startY + 0.5);
            Position goalPos = new(goalX + 0.5, goalY + 0.5);
            if (startX == goalX && startY == goalY)
            {
                return new Route([startPos], 0);
            }

            return new Route([startPos, goalPos], startPos.DistanceTo(goalPos));
        }

        if (mode == TransportMode.Ship)
        {
            return FindWaterRoute((startX, startY), (goalX, goalY));
        }

        return FindRoadRoute((startX, startY), (goalX, goalY), mode);
    }

    private Route? FindRoadRoute((uint X, uint Y) start, (uint X, uint Y) goal, TransportMode mode)
    {
        if (!IsPassableRoad(start, mode) || !IsPassableRoad(goal, mode))
        {
            return null;
        }

        return RunAStar(
            start,
            goal,
            cell => IsPassableRoad(cell, mode),
            cell => 1.0 / _roads[cell].SpeedMultiplier);
    }

    private Route? FindWaterRoute((uint X, uint Y) start, (uint X, uint Y) goal)
    {
        if (_mapService is null)
        {
            return null;
        }

        bool IsWater((uint X, uint Y) cell) =>
            _mapService.InBounds(cell.X, cell.Y) && _mapService.GetTerrain(cell.X, cell.Y) == TerrainType.Water;

        if (!IsWater(start) || !IsWater(goal))
        {
            return null;
        }

        return RunAStar(start, goal, IsWater, _ => 1.0);
    }

    private bool IsPassableRoad((uint X, uint Y) cell, TransportMode mode) =>
        _roads.TryGetValue(cell, out RoadCell? road)
        && !road.IsBlocked
        && RoadTypeInfo.Supports(road.Type, mode);

    private static Route? RunAStar(
        (uint X, uint Y) start,
        (uint X, uint Y) goal,
        Func<(uint X, uint Y), bool> canEnter,
        Func<(uint X, uint Y), double> stepCost)
    {
        if (start == goal)
        {
            return new Route([new Position(start.X + 0.5, start.Y + 0.5)], 0);
        }

        PriorityQueue<(uint X, uint Y), double> openSet = new();
        Dictionary<(uint X, uint Y), (uint X, uint Y)> cameFrom = [];
        Dictionary<(uint X, uint Y), double> gScore = new() { [start] = 0 };

        openSet.Enqueue(start, Heuristic(start, goal));

        while (openSet.TryDequeue(out (uint X, uint Y) current, out _))
        {
            if (current == goal)
            {
                return ReconstructRoute(cameFrom, current);
            }

            double currentCost = gScore[current];

            foreach ((int dx, int dy) in CardinalDirections)
            {
                long nx = current.X + dx;
                long ny = current.Y + dy;
                if (nx < 0 || ny < 0 || nx > uint.MaxValue || ny > uint.MaxValue)
                {
                    continue;
                }

                (uint X, uint Y) neighbor = ((uint)nx, (uint)ny);
                if (!canEnter(neighbor))
                {
                    continue;
                }

                double tentativeG = currentCost + stepCost(neighbor);
                if (!gScore.TryGetValue(neighbor, out double knownG) || tentativeG < knownG)
                {
                    cameFrom[neighbor] = current;
                    gScore[neighbor] = tentativeG;
                    openSet.Enqueue(neighbor, tentativeG + Heuristic(neighbor, goal));
                }
            }
        }

        return null;
    }

    private static double Heuristic((uint X, uint Y) a, (uint X, uint Y) b)
    {
        double dx = Math.Abs((double)a.X - b.X);
        double dy = Math.Abs((double)a.Y - b.Y);
        return (dx + dy) / MaxSpeedMultiplier;
    }

    private static Route ReconstructRoute(
        Dictionary<(uint X, uint Y), (uint X, uint Y)> cameFrom,
        (uint X, uint Y) current)
    {
        List<Position> points = [new Position(current.X + 0.5, current.Y + 0.5)];
        while (cameFrom.TryGetValue(current, out (uint X, uint Y) prev))
        {
            current = prev;
            points.Add(new Position(current.X + 0.5, current.Y + 0.5));
        }

        points.Reverse();

        double totalLength = 0;
        for (int i = 1; i < points.Count; i++)
        {
            totalLength += points[i - 1].DistanceTo(points[i]);
        }

        return new Route(points, totalLength);
    }
}