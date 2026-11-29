namespace TownSystem.SharedLib.Core;

/// <summary>
/// Точка на карте города в клетках.
/// </summary>
/// <param name="X">По горизонтали от левого края</param>
/// <param name="Y">По вертикали от верхнего края</param>
public readonly record struct Position(double X, double Y)
{
    /// <summary>
    /// Расстояние от этой позиции до <paramref name="other"/>
    /// </summary>
    /// <param name="other">Другая позиция</param>
    /// <returns>Расстояние</returns>
    public double DistanceTo(Position other)
    {
        var dx = X - other.X;
        var dy = Y - other.Y;
        return Math.Sqrt(dx * dx + dy * dy);
    }

    /// <summary>
    /// Клетка карты, в которую попадает позиция (дробная часть отбрасывается вниз).
    /// Единое место перевода <c>double</c> в <c>uint</c>, чтобы модули не писали приведение вручную.
    /// </summary>
    /// <param name="x">Столбец клетки</param>
    /// <param name="y">Строка клетки</param>
    /// <returns>false, если позиция отрицательная, не число или не помещается в <c>uint</c></returns>
    public bool TryToCell(out uint x, out uint y)
    {
        x = 0;
        y = 0;

        if (double.IsNaN(X) || double.IsNaN(Y))
            return false;

        var cellX = Math.Floor(X);
        var cellY = Math.Floor(Y);
        if (cellX < 0 || cellY < 0 || cellX > uint.MaxValue || cellY > uint.MaxValue)
            return false;

        x = (uint)cellX;
        y = (uint)cellY;
        return true;
    }

    /// <summary>
    /// Позиция левого верхнего угла клетки.
    /// </summary>
    /// <param name="x">Столбец клетки</param>
    /// <param name="y">Строка клетки</param>
    public static Position FromCell(uint x, uint y) => new(x, y);

    /// <inheritdoc />
    public override string ToString() => $"({X:0.#}; {Y:0.#})";
}

/// <summary>
/// Размер объекта на карте в клетках.
/// </summary>
public readonly record struct Footprint(uint Width, uint Height)
{
    /// <summary>
    /// Площадь
    /// </summary>
    public uint Size => Width * Height;
}