using System.Windows;

using TownSystem.Roads.UI.ViewModels;
using TownSystem.SharedLib.Simulation;
using TownSystem.UILib.Modules;
using TownSystem.UILib.Mvvm;

namespace TownSystem.Roads.UI;

/// <summary>
/// Подключение вкладки дорог и базового транспорта к общей оболочке приложения.
/// </summary>
public sealed class RoadsUi : IModuleUi
{
    public string Title => "Дороги и транспорт";

    public int Order => -90;

    public ModuleViewModel CreateViewModel(IWorld world) => new RoadsViewModel(world);

    public ResourceDictionary Templates { get; } = new()
    {
        Source = new Uri("pack://application:,,,/TownSystem.Roads.UI;component/Templates.xaml")
    };
}