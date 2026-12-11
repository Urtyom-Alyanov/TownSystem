using System.Windows;

using TownSystem.SharedLib.Persistence;
using TownSystem.SharedLib.Simulation;

namespace TownSystem.UIApp.Windows;

public partial class AboutWindow : Window
{
    public AboutWindow(IWorld world)
    {
        InitializeComponent();
        SaveVersionText.Text = $"Формат сохранений: v{SaveService.CurrentVersion} | Активных модулей: {world.Modules.Count}";
        ModulesList.ItemsSource = world.Modules
            .Select(m => $"{m.Name} (Order={m.Order}{(m is ISaveable s ? $", SaveKey={s.SaveKey}" : string.Empty)})")
            .ToList();
    }
}