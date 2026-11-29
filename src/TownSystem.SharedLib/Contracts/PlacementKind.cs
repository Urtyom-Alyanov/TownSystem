namespace TownSystem.SharedLib.Contracts;

/// <summary>
/// Что именно размещают на клетках карты. От вида зависит, какая местность подходит.
/// </summary>
public enum PlacementKind
{
    /// <summary>Обычное здание. Нужна свободная клетка, пригодная для застройки.</summary>
    Building,

    /// <summary>Наземная инфраструктура (дороги, пешеходные дорожки, рельсы). Любая клетка кроме воды.</summary>
    LandInfrastructure,

    /// <summary>Водная инфраструктура (порты, причалы). Только вода.</summary>
    WaterInfrastructure,

    /// <summary>Добыча ресурсов. Только клетка с непустым месторождением на суше.</summary>
    Extraction
}
