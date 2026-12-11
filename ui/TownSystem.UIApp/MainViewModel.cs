using System.Collections.ObjectModel;
using System.IO;
using System.Windows.Input;

using TownSystem.SharedLib.Events;
using TownSystem.SharedLib.Persistence;
using TownSystem.SharedLib.Simulation;
using TownSystem.UILib.Modules;
using TownSystem.UILib.Mvvm;
using TownSystem.UILib.Services;

namespace TownSystem.UIApp;

public sealed class MainViewModel : ViewModelBase, IDisposable
{
    private const string SaveFileFilter = "Сохранение TownSystem (*.json)|*.json|Все файлы (*.*)|*.*";

    private readonly IDialogService _dialogs;
    private readonly Func<(int Seed, int Width, int Height)?> _requestNewWorld;
    private readonly Func<int, int, int, (World World, ModuleCatalog Catalog)> _worldFactory;
    private readonly Action<IWorld> _showAbout;
    private readonly Action _requestExit;

    private World _world = null!;
    private SimulationRunner _runner = null!;
    private IDisposable? _tickSubscription;
    private IDisposable? _failSubscription;

    private IReadOnlyList<ModuleViewModel> _tabs = [];
    private ModuleViewModel? _selectedTab;
    private string _simulationTimeText = string.Empty;
    private double _selectedSpeed = 60;
    private bool _isRunning;
    private string? _currentSavePath;
    private string _statusMessage = "Готово";
    private int _moduleCount;

    public MainViewModel(
        World world,
        ModuleCatalog catalog,
        IDialogService dialogs,
        Func<(int Seed, int Width, int Height)?> requestNewWorld,
        Func<int, int, int, (World World, ModuleCatalog Catalog)> worldFactory,
        Action<IWorld> showAbout,
        Action requestExit)
    {
        _dialogs = dialogs ?? throw new ArgumentNullException(nameof(dialogs));
        _requestNewWorld = requestNewWorld ?? throw new ArgumentNullException(nameof(requestNewWorld));
        _worldFactory = worldFactory ?? throw new ArgumentNullException(nameof(worldFactory));
        _showAbout = showAbout ?? throw new ArgumentNullException(nameof(showAbout));
        _requestExit = requestExit ?? throw new ArgumentNullException(nameof(requestExit));

        StartPauseCommand = new RelayCommand(ToggleStartPause);
        StepCommand = new RelayCommand(StepOnce, () => !IsRunning);
        NewWorldCommand = new RelayCommand(CreateNewWorld);
        SaveCommand = new RelayCommand(Save);
        SaveAsCommand = new RelayCommand(SaveAs);
        LoadCommand = new RelayCommand(Load);
        ShowAboutCommand = new RelayCommand(() => _showAbout(_world));
        ExitCommand = new RelayCommand(() => _requestExit());

        AttachSession(world, catalog);
        AddLog("Приложение запущено. Симуляция готова к работе.");
    }

    public IReadOnlyList<double> AvailableSpeeds { get; } = [1, 10, 60, 360, 1440];

    public ObservableCollection<string> EventLog { get; } = [];

    public IReadOnlyList<ModuleViewModel> Tabs
    {
        get => _tabs;
        private set => SetProperty(ref _tabs, value);
    }

    public ModuleViewModel? SelectedTab
    {
        get => _selectedTab;
        set => SetProperty(ref _selectedTab, value);
    }

    public string SimulationTimeText
    {
        get => _simulationTimeText;
        private set => SetProperty(ref _simulationTimeText, value);
    }

    public double SelectedSpeed
    {
        get => _selectedSpeed;
        set
        {
            if (SetProperty(ref _selectedSpeed, value))
            {
                _world.Clock.SetSpeed(value);
                StatusMessage = $"Скорость симуляции: x{value:0}";
            }
        }
    }

    public bool IsRunning
    {
        get => _isRunning;
        private set
        {
            if (SetProperty(ref _isRunning, value))
            {
                OnPropertyChanged(nameof(StartPauseButtonText));
                OnPropertyChanged(nameof(SimulationStateText));
            }
        }
    }

    public string StartPauseButtonText => IsRunning ? "Пауза" : "Старт";

    public string SimulationStateText => IsRunning ? "Идёт" : "Пауза";

    public string? CurrentSavePath
    {
        get => _currentSavePath;
        private set
        {
            if (SetProperty(ref _currentSavePath, value))
            {
                OnPropertyChanged(nameof(CurrentSaveFileName));
            }
        }
    }

    public string CurrentSaveFileName => string.IsNullOrEmpty(CurrentSavePath)
        ? "Не сохранено"
        : Path.GetFileName(CurrentSavePath);

    public string StatusMessage
    {
        get => _statusMessage;
        private set => SetProperty(ref _statusMessage, value);
    }

    public int ModuleCount
    {
        get => _moduleCount;
        private set => SetProperty(ref _moduleCount, value);
    }

    public ICommand StartPauseCommand { get; }

    public ICommand StepCommand { get; }

    public ICommand NewWorldCommand { get; }

    public ICommand SaveCommand { get; }

    public ICommand SaveAsCommand { get; }

    public ICommand LoadCommand { get; }

    public ICommand ShowAboutCommand { get; }

    public ICommand ExitCommand { get; }

    public void Dispose()
    {
        DetachCurrentSession();
    }

    private void AttachSession(World world, ModuleCatalog catalog)
    {
        DetachCurrentSession();

        _world = world;
        _world.Clock.SetSpeed(SelectedSpeed);
        _runner = new SimulationRunner(_world);
        _runner.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(SimulationRunner.IsRunning))
            {
                IsRunning = _runner.IsRunning;
            }
        };

        _tickSubscription = _world.Events.Subscribe<TickCompleted>(_ => UpdateTimeText());
        _failSubscription = _world.Events.Subscribe<ModuleFailed>(e =>
        {
            string msg = $"Ошибка в модуле '{e.ModuleName}': {e.Error.Message}";
            StatusMessage = msg;
            AddLog(msg);
        });

        Tabs = catalog.CreateTabs(_world);
        SelectedTab = Tabs.FirstOrDefault();
        ModuleCount = _world.Modules.Count;
        IsRunning = false;
        UpdateTimeText();
    }

    private void DetachCurrentSession()
    {
        _runner?.Stop();
        _tickSubscription?.Dispose();
        _failSubscription?.Dispose();
        _tickSubscription = null;
        _failSubscription = null;

        foreach (ModuleViewModel tab in _tabs)
        {
            tab.Dispose();
        }
    }

    private void ToggleStartPause()
    {
        if (_runner.IsRunning)
        {
            _runner.Stop();
            _world.Clock.Pause();
            StatusMessage = "Симуляция на паузе.";
            AddLog("Симуляция поставлена на паузу.");
        }
        else
        {
            _world.Clock.Resume();
            _runner.Start();
            StatusMessage = "Симуляция запущена.";
            AddLog("Симуляция запущена.");
        }
    }

    private void StepOnce()
    {
        if (_runner.IsRunning)
        {
            return;
        }

        _world.Clock.Resume();
        _world.Update(TimeSpan.FromSeconds(1));
        _world.Clock.Pause();
        UpdateTimeText();
        RefreshAllTabs();
        StatusMessage = $"Выполнен шаг симуляции ({SimulationTimeText}).";
    }

    private void CreateNewWorld()
    {
        bool wasRunning = _runner.IsRunning;
        _runner.Stop();

        (int Seed, int Width, int Height)? settings = _requestNewWorld();
        if (settings is null)
        {
            if (wasRunning)
            {
                _runner.Start();
            }

            return;
        }

        try
        {
            (World newWorld, ModuleCatalog newCatalog) = _worldFactory(settings.Value.Seed, settings.Value.Width, settings.Value.Height);
            AttachSession(newWorld, newCatalog);
            CurrentSavePath = null;
            StatusMessage = $"Создан новый мир (seed={settings.Value.Seed}, {settings.Value.Width}x{settings.Value.Height}).";
            AddLog(StatusMessage);
        }
        catch (Exception ex)
        {
            _dialogs.ShowError($"Не удалось создать новый мир: {ex.Message}");
        }
    }

    private void Save()
    {
        if (string.IsNullOrWhiteSpace(CurrentSavePath))
        {
            SaveAs();
            return;
        }

        SaveTo(CurrentSavePath);
    }

    private void SaveAs()
    {
        string defaultName = $"town_{_world.Clock.Now:yyyyMMdd_HHmm}.json";
        string? path = _dialogs.PickSaveFile(SaveFileFilter, defaultName);
        if (string.IsNullOrWhiteSpace(path))
        {
            return;
        }

        SaveTo(path);
    }

    private void SaveTo(string path)
    {
        try
        {
            SaveService.SaveToFile(_world, path);
            CurrentSavePath = path;
            StatusMessage = $"Мир сохранён: {Path.GetFileName(path)}";
            AddLog(StatusMessage);
        }
        catch (Exception ex)
        {
            _dialogs.ShowError($"Ошибка сохранения: {ex.Message}");
            AddLog($"Ошибка сохранения: {ex.Message}");
        }
    }

    private void Load()
    {
        string? path = _dialogs.PickOpenFile(SaveFileFilter);
        if (string.IsNullOrWhiteSpace(path))
        {
            return;
        }

        bool wasRunning = _runner.IsRunning;
        _runner.Stop();

        try
        {
            SaveService.LoadFromFile(_world, path);
            CurrentSavePath = path;
            UpdateTimeText();
            RefreshAllTabs();
            StatusMessage = $"Мир загружен: {Path.GetFileName(path)}";
            AddLog(StatusMessage);
        }
        catch (Exception ex)
        {
            _dialogs.ShowError($"Ошибка загрузки: {ex.Message}");
            AddLog($"Ошибка загрузки: {ex.Message}");
        }
        finally
        {
            if (wasRunning)
            {
                _runner.Start();
            }
        }
    }

    private void RefreshAllTabs()
    {
        foreach (ModuleViewModel tab in Tabs)
        {
            tab.Refresh();
        }
    }

    private void UpdateTimeText() => SimulationTimeText = _world.Clock.Now.ToString("dd.MM.yyyy HH:mm");

    private void AddLog(string message)
    {
        EventLog.Insert(0, $"[{DateTime.Now:HH:mm:ss}] {message}");
        while (EventLog.Count > 50)
        {
            EventLog.RemoveAt(EventLog.Count - 1);
        }
    }
}