using TownSystem.SharedLib.Core;

namespace TownSystem.SharedLib.Contracts;

/// <summary>
/// Тип местности клетки.
/// </summary>
public enum TerrainType { Plain, Forest, Hills, Mountain, Water, Swamp }

/// <summary>
/// Месторождение в клетке.
/// </summary>
/// <param name="Resource">Вид ресурса</param>
/// <param name="Amount">Количество оставшегося ресурса</param>
public sealed record ResourceDeposit(ItemType Resource, double Amount);

/// <summary>
/// Карта города. Регистрируется в мире как <c>IMapService</c>. Все остальные модули
/// узнают рельеф, воду и месторождения только через этот интерфейс.
/// </summary>
public interface IMapService
{
    /// <summary>
    /// Ширина карты в клетках.
    /// </summary>
    uint Width { get; }

    /// <summary>
    /// Высота карты в клетках.
    /// </summary>
    uint Height { get; }

    /// <summary>
    /// Клетка внутри карты.
    /// </summary>
    bool InBounds(uint x, uint y);

    /// <summary>
    /// Тип местности клетки.
    /// </summary>
    TerrainType GetTerrain(uint x, uint y);

    /// <summary>
    /// Можно ли строить в клетке.
    /// </summary>
    bool IsBuildable(uint x, uint y);

    /// <summary>
    /// Месторождение в клетке или null.
    /// </summary>
    ResourceDeposit? GetDeposit(uint x, uint y);

    /// <summary>
    /// Добывает из месторождения до <paramref name="amount"/>.
    /// </summary>
    /// <returns>Cколько реально извлечено</returns>
    double Extract(uint x, uint y, double amount);

    /// <summary>
    /// Можно ли разместить объект на всём прямоугольнике клеток (местность подходит и клетки свободны).
    /// Ничего не занимает: удобно для подсветки и проверки перед постройкой.
    /// </summary>
    /// <param name="x">Столбец левой клетки</param>
    /// <param name="y">Строка верхней клетки</param>
    /// <param name="width">Ширина в клетках (больше нуля)</param>
    /// <param name="height">Высота в клетках (больше нуля)</param>
    /// <param name="kind">Что размещаем</param>
    /// <returns>false, если участок выходит за карту или хотя бы одна клетка не подходит</returns>
    bool CanPlaceArea(uint x, uint y, uint width, uint height, PlacementKind kind);

    /// <summary>
    /// Занимает прямоугольник клеток целиком или не занимает ничего. Единственный источник правды
    /// о занятости клеток: здания, дороги, порты и добыча занимают место только через этот метод.
    /// </summary>
    /// <returns>true, если участок занят; false, если он не подошёл (ничего не изменено)</returns>
    bool TryOccupyArea(uint x, uint y, uint width, uint height, PlacementKind kind);

    /// <summary>
    /// Освобождает прямоугольник клеток (снос здания, разбор дороги).
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Участок выходит за карту или имеет нулевой размер</exception>
    void ReleaseArea(uint x, uint y, uint width, uint height);
}