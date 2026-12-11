# Руководство для разработчиков и AI-ассистентов

## 1. Структура репозитория

Все проекты в решении [TownSystem.slnx](TownSystem.slnx) обязаны лежать строго в одной из трёх папок:

| Папка | Назначение | TargetFramework |
|---|---|---|
| `src/TownSystem.<Sphere>/` | Бизнес-логика модуля (без WPF-зависимостей) | `net10.0` |
| `tests/TownSystem.<Sphere>.Tests/` | Юнит- и интеграционные тесты (`xUnit` / `NUnit`) | `net10.0` |
| `ui/TownSystem.<Sphere>.UI/` | WPF-интерфейс модуля, а также `TownSystem.UILib` и `TownSystem.UIApp` | `net10.0-windows` |

### Существующие модули и контракты

Общее ядро находится в `src/TownSystem.SharedLib/`:
- **`Core/`**: `IEntity`, `EntityBase`, `EntityId`, `Position` (перевод в клетку — только через `Position.TryToCell`), `ItemType`, `Inventory`.
- **`Simulation/`**: `IWorld`, `World`, `ISimulationModule`, `SimulationClock`, `TickContext`.
- **`Events/`**: `IEventBus`, `EventBus`, `IWorldEvent`, `CommonEvents` (`TickCompleted`, `ModuleFailed`, `EmergencyReported`, `EmergencyResolved`, `EmergencyCancelled`, `EnvironmentImpact`, `BuildingAdded`, `BuildingRemoved`).
- **`Persistence/`**: `ISaveable`, `SaveService`.
- **`Emergencies/`**: `EmergencyModule`, `EmergencyManagementService`, `EmergencyIncident`, `EmergencyStatus`.
- **`Contracts/`** — общие сервисы и их текущие реализации:

| Контракт (`SharedLib.Contracts`) | Реализация | `Order` | UI-модуль |
|---|---|---|---|
| `IMapService` | `TownSystem.Map` (`MapModule`) | `-100` | `TownSystem.Map.UI` (`MapUi`) |
| `IRoadNetwork` | `TownSystem.Roads` (`RoadsModule`) | `-90` | `TownSystem.Roads.UI` (`RoadsUi`) |
| `IBuildingRegistry` | `TownSystem.Residential` (`ResidentialModule`) | `-50` | `TownSystem.Residential.UI` (`ResidentialUi`) |
| `IPopulationService` | `TownSystem.Population` (`PopulationModule`) | `-48` | `TownSystem.Population.UI` (`PopulationUi`) |
| `IEmergencyManagementService` | `TownSystem.SharedLib` (`EmergencyModule`) | `0` | — |
| `IEducationService` | `TownSystem.Education` (`EducationModule`) | `0` | `TownSystem.Education.UI` (`EducationUi`) |
| `IHRService` | `TownSystem.HR` (`HRModule`) | `0` | `TownSystem.HR.UI` (`HRUi`) |
| *(внутренние сервисы пожарной службы)* | `TownSystem.FireService` (`FireServiceModule`) | `0` | — |

### Создание новых проектов

- **Нельзя** создавать проекты в корне репозитория. CI проверяет, что все `.csproj` лежат внутри `src/`, `tests/` или `ui/`, совпадают со своими папками в `TownSystem.slnx` и не содержат битых `<ProjectReference>`.
- **Рекомендуемый способ (CLI):**
  ```bash
  dotnet new classlib -o src/TownSystem.MySphere
  dotnet sln TownSystem.slnx add src/TownSystem.MySphere

  dotnet new xunit -o tests/TownSystem.MySphere.Tests
  dotnet sln TownSystem.slnx add tests/TownSystem.MySphere.Tests
  ```
- **В Visual Studio:** папки `/src/`, `/tests/`, `/ui/` в `TownSystem.slnx` — виртуальные. При создании проекта через *Add → New Project* обязательно дописывайте `\src`, `\tests` или `\ui` в поле **Location**. Если проект переносился вручную, проверьте относительные пути `<ProjectReference>` в зависимых `.csproj`.

---

## 2. Сборка, тесты и кодстайл (требования CI)

Перед открытием PR убедитесь, что проходят все проверки из `.github/workflows/ci.yml`:
1. Структура проектов в `TownSystem.slnx` и все `<ProjectReference>` валидны.
2. Решение собирается в конфигурации `Release` без ошибок.
3. Все тесты проходят, а общее покрытие строк **≥ 70%**.
4. Код соответствует `.editorconfig` (`dotnet format --verify-no-changes --no-restore`).

**Windows:**
```powershell
dotnet restore TownSystem.slnx
dotnet build TownSystem.slnx --configuration Release --no-restore
dotnet test TownSystem.slnx --configuration Release --no-build
dotnet format --verify-no-changes --no-restore
```

**Linux / macOS** (нужно `EnableWindowsTargeting=true`, так как UI-проекты нацелены на `net10.0-windows`):
```bash
dotnet restore TownSystem.slnx -p:EnableWindowsTargeting=true
dotnet build TownSystem.slnx --configuration Release --no-restore -p:EnableWindowsTargeting=true
dotnet test TownSystem.slnx --configuration Release --no-build -p:EnableWindowsTargeting=true
EnableWindowsTargeting=true dotnet format --no-restore
EnableWindowsTargeting=true dotnet format --verify-no-changes --no-restore
```

---

## 3. Как подключить свой модуль

### Шаг 1. Логика (`src/TownSystem.<Sphere>`)

Модуль реализует `ISimulationModule` и (если хранит состояние) `ISaveable`:

```csharp
using System.Text.Json.Nodes;

using TownSystem.SharedLib.Contracts;
using TownSystem.SharedLib.Events;
using TownSystem.SharedLib.Persistence;
using TownSystem.SharedLib.Simulation;

public sealed class PoliceModule : ISimulationModule, ISaveable
{
    private IWorld _world = null!;
    private readonly List<PatrolCar> _cars = new();

    public string Name => "Police";
    public string SaveKey => "police";
    public int Order => 0;

    public void Initialize(IWorld world)
    {
        _world = world;
        world.RegisterService<IPoliceService>(new PoliceService(_cars)); // если нужен другим модулям
        world.Events.Subscribe<EmergencyReported>(OnEmergency);          // подписка на события
    }

    public void OnWorldReady()
    {
        // Чужие сервисы запрашиваем только здесь или в Tick (TryGetService — для необязательных)
        var roads = _world.TryGetService<IRoadNetwork>(out var r) ? r : null;
    }

    public void Tick(TickContext context)
    {
        foreach (var car in _cars)
        {
            car.Update(context.Delta);
        }
    }

    public JsonNode Save() => new JsonObject();
    public void Load(JsonNode state) { }
}
```

### Шаг 2. Интерфейс (`ui/TownSystem.<Sphere>.UI`)

Используйте базовые классы из `TownSystem.UILib`:
- `ModuleViewModel` — базовая ViewModel вкладки (сама подписывается на `TickCompleted` и вызывает `Refresh()` раз в `RefreshEveryTicks` тактов; симуляция через `SimulationRunner` работает в UI-потоке, поэтому `ObservableCollection` можно обновлять напрямую).
- `EntityListViewModel<T>`, `ViewModelBase`, `ObservableObject`, `RelayCommand`, `IDialogService` / `DialogService`.
- `IModuleUi` — точка подключения вкладки в оболочку.

```csharp
using System.Windows;

using TownSystem.SharedLib.Simulation;
using TownSystem.UILib.Modules;
using TownSystem.UILib.Mvvm;

public sealed class PoliceViewModel : ModuleViewModel
{
    public EntityListViewModel<PatrolCar> Cars { get; } = new();

    public PoliceViewModel(IWorld world) : base(world, "Полиция")
    {
        Refresh();
    }

    public override void Refresh() => Cars.Load(/* актуальные данные модуля */);
}

public sealed class PoliceUi : IModuleUi
{
    public string Title => "Полиция";
    public int Order => 0; // меньше — левее

    public ModuleViewModel CreateViewModel(IWorld world) => new PoliceViewModel(world);

    public ResourceDictionary? Templates { get; } = new()
    {
        Source = new Uri("pack://application:,,,/TownSystem.Police.UI;component/Templates.xaml")
    };
}
```

`Templates.xaml`:
```xml
<DataTemplate DataType="{x:Type vm:PoliceViewModel}">
    <views:PoliceView />
</DataTemplate>
```

### Шаг 3. Регистрация в оболочке (`ui/TownSystem.UIApp/App.xaml.cs`)

Добавляется одна строка в `Catalog` внутри `App.OnStartup`:

```csharp
Catalog.Register(new PoliceModule(), new PoliceUi());
```

`ModuleCatalog` сам регистрирует модули в `World`, вызывает `World.Start()`, подключает `Templates` в `Resources` и создаёт вкладки в `MainWindow` в порядке `IModuleUi.Order`.

---

## 4. Архитектурные правила

### Зависимости и жизненный цикл
- **Нет прямых ссылок между проектами сфер (`src/`):** модули ссылаются только на `TownSystem.SharedLib` и общаются через контракты (`IWorld.RegisterService` / `GetService` / `TryGetService`) и шину событий (`IEventBus`).
- **UI-проект сферы** (`ui/TownSystem.<Sphere>.UI`) ссылается только на свою сферу, `TownSystem.SharedLib` и `TownSystem.UILib`.
- **Оболочка** (`ui/TownSystem.UIApp`) — единственное место, которое ссылается на проекты модулей для регистрации их в `ModuleCatalog`.
- **Чужие сервисы** нельзя запрашивать в `Initialize()` — только в `OnWorldReady()` или `Tick()`.
- **Порядок `Order`:** меньше — раньше (карта `-100`, дороги `-90`, здания `-50`, население `-48`, остальные `0`).
- **Устойчивость к ошибкам:** `World` перехватывает исключения из `Tick` модуля и публикует `ModuleFailed`, не роняя остальные модули.

### Здания и карта
- **Реестр зданий (`IBuildingRegistry`)** реализован в `TownSystem.Residential` (`Order = -50`). Остальные модули используют его через сервис `IBuildingRegistry` и свои реестры не создают.
- **Регистрация зданий:** модуль создаёт тип здания (реализует `IBuilding` с нужной `BuildingCategory`) и добавляет его через `IBuildingRegistry.TryAdd()`. Реестр сам публикует `BuildingAdded`. Если `TryAdd` вернул `false` (место занято), модуль обязан обработать отказ и не считать здание построенным.
- **Занятость клеток — единый источник правды в `IMapService`:**
  - `CanPlaceArea(x, y, width, height, kind)` — проверка участка без изменений (для подсветки и валидации);
  - `TryOccupyArea(x, y, width, height, kind)` — атомарное занятие прямоугольника клеток;
  - `ReleaseArea(x, y, width, height)` — освобождение клеток (снос, разбор дороги).
- **`PlacementKind`**: `Building` (здания), `LandInfrastructure` (дороги/дорожки), `WaterInfrastructure` (порты/причалы), `Extraction` (добыча).
- **Координаты:** перевод `Position` (`double`) в клетку (`uint`) выполняется только через `Position.TryToCell`.

### Сохранение
- Модуль с состоянием реализует `ISaveable` с уникальным `SaveKey` (имя сферы в нижнем регистре, например `"population"`, `"residential"`).
- `SaveService` сохраняет и загружает состояние всех `ISaveable`-модулей мира.

### Изменения в `TownSystem.SharedLib` и общие события
- Изменения в `SharedLib` идут через отдельный PR с уведомлением команды.
- Новые события добавляются в `SharedLib`, только если они нужны **минимум двум модулям** (внутримодульные события остаются внутри своего модуля).
- Существующие события и контракты не ломаем и не удаляем — только расширяем обратно совместимо.
- Поля общих событий используют только типы из `SharedLib` (`EntityId`, `Position`, `ItemType` и т. д.), тип — неизменяемый `sealed record`, имя — в прошедшем времени.
- Тематические события выносятся в отдельные файлы (`EmergencyEvents.cs`, `EconomyEvents.cs`), а `CommonEvents.cs` остаётся для базовых событий мира.
