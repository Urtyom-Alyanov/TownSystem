# Как подключить свой модуль

## 1. Логика (src/TownSystem.<Sphere>)

```csharp
public sealed class PoliceModule : ISimulationModule, ISaveable
{
    private IWorld _world = null!;
    private readonly List<PatrolCar> _cars = new();

    public string Name => "Police";
    public string SaveKey => "police";

    public void Initialize(IWorld world)
    {
        _world = world;
        world.RegisterService<IPoliceService>(new PoliceService(_cars)); // если нужен другим модулям
        world.Events.Subscribe<EmergencyReported>(OnEmergency);          // реакция на бедствия
    }

    public void OnWorldReady()
    {
        var roads = _world.GetService<IRoadNetwork>(); // чужие сервисы — только здесь или в Tick
    }

    public void Tick(TickContext ctx) { foreach (var car in _cars) car.Update(ctx.Delta); }

    public JsonNode Save() => /* состояние в JsonObject */;
    public void Load(JsonNode state) { /* восстановить */ }
}
```

## 2. Интерфейс (ui/TownSystem.<Sphere>.UI)

```csharp
public sealed class PoliceViewModel : ModuleViewModel
{
    public EntityListViewModel<PatrolCar> Cars { get; } = new();
    public PoliceViewModel(IWorld world) : base(world, "Полиция") { Refresh(); }
    public override void Refresh() => Cars.Load(/* данные модуля */);
}

public sealed class PoliceUi : IModuleUi
{
    public string Title => "Полиция";
    public ModuleViewModel CreateViewModel(IWorld world) => new PoliceViewModel(world);
    public ResourceDictionary? Templates { get; } = new ResourceDictionary { Source = new Uri("pack://application:,,,/TownSystem.Police.UI;component/Templates.xaml") };
}
```

`Templates.xaml`:
```xml
<DataTemplate DataType="{x:Type vm:PoliceViewModel}"><views:PoliceView/></DataTemplate>
```

## 3. Регистрация (одна строка в оболочке, делает владелец варианта 6)

```csharp
catalog.Register(new PoliceModule(), new PoliceUi());
```

## 4. Оболочка (вариант 6) — вкладки

```xml
<TabControl ItemsSource="{Binding Tabs}">
    <TabControl.ItemTemplate><DataTemplate><TextBlock Text="{Binding Title}"/></DataTemplate></TabControl.ItemTemplate>
</TabControl>
```
Содержимое вкладки подбирается автоматически по DataTemplate из шага 2.

## Правила
- Между проектами сфер нет ссылок друг на друга: только SharedLib и шина событий.
- Чужие сервисы — только в `OnWorldReady` или `Tick`, не в `Initialize`.
- Порядок: `Order` меньше — раньше (карта -100, дороги -90, здания и люди -50, остальные 0).
- Изменения в SharedLib — только через PR с уведомлением всех.

## Архитектурные договорённости

### Здания и карта
- **Реестр зданий** (`IBuildingRegistry`) реализует только автор варианта 3. Он регистрируется как сервис в `Initialize` с `Order = -50`. Остальные модули пользуются готовой реализацией и свои реестры не создают. Пока реестр не готов, пишем на заглушке интерфейса.
- **Регистрация зданий.** Каждый модуль создаёт свои типы зданий (реализуют `IBuilding` с нужной `Category`) и добавляет их через `IBuildingRegistry.TryAdd()`. Реестр сам публикует `BuildingAdded`. `TryAdd` может вернуть `false` (место занято): модуль обязан это обработать и не считать здание построенным.
- **Занятость клеток: единый источник правды — карта.** Всё занимается и освобождается только через `IMapService`:
  - `CanPlaceArea` проверяет участок, ничего не меняя (для подсветки и проверок);
  - `TryOccupyArea` занимает участок целиком или не занимает ничего;
  - `ReleaseArea` освобождает участок (снос, разбор дороги).
  Реестр зданий вызывает `TryOccupyArea` в `TryAdd` (с учётом `Footprint`) и `ReleaseArea` в `Remove`.
- **`PlacementKind`** определяет, что размещаем: `Building` — здания; `LandInfrastructure` — дороги и дорожки; `WaterInfrastructure` — порты и причалы; `Extraction` — добыча. Дорога занимает клетки как `LandInfrastructure`, поэтому здание поверх неё не встанет и отдельный `IsRoad` не нужен.
- Позицию (`double`) в клетку (`uint`) переводим только через `Position.TryToCell`, приведение вручную не пишем.

### Взаимодействие модулей
- **Сервисы** через `IWorld` (`RegisterService` / `GetService`) — получение данных и функциональности. **События** через `IEventBus` — уведомления о том, что произошло.
- Проекты сфер ссылаются только на `TownSystem.SharedLib`, друг на друга нет. Исключение: оболочка (`UIApp`) ссылается на проекты модулей, чтобы их зарегистрировать. UI-проект сферы ссылается на свою сферу, SharedLib и UILib.
- Чужие сервисы берём в `OnWorldReady()` или `Tick()`, не в `Initialize()`.

### Подключение к приложению
Оболочка, `SimulationRunner`, `ModuleCatalog` и сохранение — автор варианта 6. Каждый разработчик добавляет одну строку регистрации своего модуля и UI в общий файл регистрации (UIApp) через PR. Слияние только если сборка проходит.

### Сохранение
Модуль с состоянием реализует `ISaveable` (`SaveKey` — имя сферы). Для карты достаточно хранить seed генератора, размеры, остатки месторождений и занятые клетки.

### Общие события
Новые события в SharedLib добавлять можно, если:
- событие нужно минимум двум модулям (внутримодульные остаются в модуле);
- существующие записи не меняем и не удаляем, только добавляем;
- в полях только типы SharedLib (`EntityId`, `Position`, `ItemType`...), запись неизменяемая, имя в прошедшем времени;
- изменение идёт через PR с уведомлением в чате;
- новые события кладём в отдельные файлы по теме (`EmergencyEvents.cs`, `EconomyEvents.cs`), а `CommonEvents.cs` оставляем для самых общих.
