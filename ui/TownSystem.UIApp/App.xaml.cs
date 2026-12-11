using System.Windows;

using TownSystem.Education;
using TownSystem.Education.UI;
using TownSystem.FireService.Modules;
using TownSystem.HR;
using TownSystem.HR.UI;
using TownSystem.Map.Services;
using TownSystem.Map.UI;
using TownSystem.Population;
using TownSystem.Population.UI;
using TownSystem.Residential;
using TownSystem.Residential.UI;
using TownSystem.Roads;
using TownSystem.Roads.UI;
using TownSystem.SharedLib.Emergencies;
using TownSystem.SharedLib.Simulation;
using TownSystem.UIApp.Windows;
using TownSystem.UILib.Modules;
using TownSystem.UILib.Services;

namespace TownSystem.UIApp;

public partial class App : Application
{
    private bool _templatesMerged;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        DialogService dialogService = new();
        (World world, ModuleCatalog catalog) = CreateWorldSession(seed: 42, width: 100, height: 100);

        MainWindow mainWindow = new();
        MainViewModel viewModel = new(
            world,
            catalog,
            dialogService,
            requestNewWorld: () =>
            {
                NewWorldWindow dialog = new() { Owner = mainWindow };
                return dialog.ShowDialog() == true
                    ? (dialog.Seed, dialog.MapWidth, dialog.MapHeight)
                    : null;
            },
            worldFactory: CreateWorldSession,
            showAbout: currentWorld =>
            {
                AboutWindow about = new(currentWorld) { Owner = mainWindow };
                about.ShowDialog();
            },
            requestExit: mainWindow.Close);

        mainWindow.DataContext = viewModel;
        mainWindow.Show();
    }

    private (World World, ModuleCatalog Catalog) CreateWorldSession(int seed, int width, int height)
    {
        World world = new();
        ModuleCatalog catalog = new();

        MapModule mapModule = new(new MapGenerator(seed).Generate(width, height));

        catalog
            .Register(mapModule, new MapUi(mapModule))
            .Register(new RoadsModule(), new RoadsUi())
            .Register(new ResidentialModule(), new ResidentialUi())
            .Register(new PopulationModule(), new PopulationUi())
            .Register(new EmergencyModule())
            .Register(new EducationModule(), new EducationUi())
            .Register(new HRModule(), new HRUi())
            .Register(new FireServiceModule());

        catalog.RegisterInto(world);

        if (!_templatesMerged)
        {
            catalog.MergeTemplatesInto(Resources);
            _templatesMerged = true;
        }

        return (world, catalog);
    }
}