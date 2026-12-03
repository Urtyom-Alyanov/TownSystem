
using System.Windows;
using System.Windows.Controls;

using TownSystem.FireService.Models;
using TownSystem.FireService.Services;

using TownSystem.Map.Models;
using TownSystem.SharedLib.Events;
using TownSystem.SharedLib.Contracts;
using TownSystem.SharedLib.Core;
using TownSystem.SharedLib.Emergencies;

using MapModel = TownSystem.Map.Models.Map;

namespace TownSystem.Map.UI.Views;

public partial class FireServicePanel : UserControl
{
    private readonly IFireServiceManagementService _fireService;
    private readonly IEmergencyManagementService _emergencies;
    private readonly MapModel _map;

    private int? _selectedX;
    private int? _selectedY;

    public FireServicePanel(
        IFireServiceManagementService fireService,
        IEmergencyManagementService emergencies,
        MapModel map)
    {
        InitializeComponent();

        _fireService = fireService;
        _emergencies = emergencies;
        _map = map;

        RefreshData();
    }

    public void SetSelectedCell(int x, int y)
    {
        _selectedX = x;
        _selectedY = y;

        SelectedCellText.Text =
            $"Выбранный участок: X {x}, Y {y}";

        StatusText.Text = "Участок выбран.";
    }

    public void RefreshData()
    {
        EntityId? stationId =
            (StationList.SelectedItem as FireStation)?.Id;

        EntityId? teamId =
            (TeamList.SelectedItem as RescueTeam)?.Id;

        EntityId? incidentId =
            (IncidentList.SelectedItem as EmergencyIncident)?.Id;

        StationList.ItemsSource = _fireService.Stations
            .OrderBy(station => station.Name)
            .ToList();

        StationList.SelectedItem =
            _fireService.Stations.FirstOrDefault(
                station => station.Id == stationId);

        IncidentList.ItemsSource = _emergencies.Incidents
            .OrderByDescending(incident => incident.CreatedAt)
            .ToList();

        IncidentList.SelectedItem =
            _emergencies.Incidents.FirstOrDefault(
                incident => incident.Id == incidentId);

        RefreshTeams(teamId);
        RefreshStationInfo();
        RefreshIncidentInfo();
    }

    private void RefreshTeams(EntityId? selectedTeamId = null)
    {
        TeamList.ItemsSource = StationList.SelectedItem is FireStation station
            ? _fireService.GetTeamsAtStation(station.Id)
                .OrderBy(team => team.Name)
                .ToList()
            : new List<RescueTeam>();

        TeamList.SelectedItem =
            (TeamList.ItemsSource as IEnumerable<RescueTeam>)?
            .FirstOrDefault(team => team.Id == selectedTeamId);

        RefreshFirefighters();
    }

    private void RefreshFirefighters()
    {
        FirefighterList.ItemsSource =
            TeamList.SelectedItem is RescueTeam team
                ? team.Members.ToList()
                : new List<Firefighter>();
    }

    private void RefreshStationInfo()
    {
        if (StationList.SelectedItem is not FireStation station)
        {
            StationInfo.Text = "Станция не выбрана.";
            return;
        }

        FireStationOverview? overview =
            _fireService.GetStationOverview(station.Id);

        if (overview is null)
            return;

        StationInfo.Text =
            $"{station.Name}\n" +
            $"Координаты: {station.Position}\n" +
            $"Вместимость: {station.Capacity}\n" +
            $"Износ: {station.Wear:P0}\n" +
            $"Состояние: {(station.IsOperational ? "Работает" : "Не работает")}\n" +
            $"Команд: {overview.TeamCount}\n" +
            $"Пожарных: {overview.FirefighterCount}\n" +
            $"Свободных мест: {overview.FreeCapacity}";
    }

    private void RefreshIncidentInfo()
    {
        if (IncidentList.SelectedItem is not EmergencyIncident incident)
        {
            IncidentInfo.Text = "";
            return;
        }

        IncidentInfo.Text =
            $"Тип: {incident.Kind}\n" +
            $"Тяжесть: {incident.Severity}/5\n" +
            $"Статус: {incident.Status}\n" +
            $"Координаты: {incident.Location}";
    }

    private void StationList_SelectionChanged(
        object sender,
        SelectionChangedEventArgs e)
    {
        RefreshTeams();
        RefreshStationInfo();
    }

    private void TeamList_SelectionChanged(
        object sender,
        SelectionChangedEventArgs e)
    {
        RefreshFirefighters();
    }

    private void IncidentList_SelectionChanged(
        object sender,
        SelectionChangedEventArgs e)
    {
        RefreshIncidentInfo();
    }

    private void CreateStation_Click(
        object sender,
        RoutedEventArgs e)
    {
        if (_selectedX is not int x || _selectedY is not int y)
        {
            ShowError("Сначала выбери клетку на карте.");
            return;
        }

        if (string.IsNullOrWhiteSpace(StationNameInput.Text) ||
            !uint.TryParse(StationCapacityInput.Text, out uint capacity) ||
            capacity == 0)
        {
            ShowError("Проверь название и вместимость станции.");
            return;
        }

        const uint width = 2;
        const uint height = 2;

        if (x + width > _map.Width || y + height > _map.Height)
        {
            ShowError("Станция не помещается на карте.");
            return;
        }

        if (!IsStationAreaFree(x, y, width, height))
        {
            ShowError("Этот участок пересекается с другой пожарной станцией.");
            return;
        }

        // Проверяем, что весь участок подходит для застройки.
        for (int dy = 0; dy < (int)height; dy++)
        {
            for (int dx = 0; dx < (int)width; dx++)
            {
                if (!_map.GetCell(x + dx, y + dy).CanBuild)
                {
                    ShowError(
                        $"Клетка ({x + dx}; {y + dy}) не подходит для размещения.");
                    return;
                }
            }
        }

        var station = new FireStation(
            StationNameInput.Text.Trim(),
            new Position(x, y),
            new Footprint(width, height),
            capacity);

        if (!_fireService.TryRegisterStation(station))
        {
            ShowError("Не удалось зарегистрировать станцию.");
            return;
        }

        RefreshData();

        StationList.SelectedItem =
            _fireService.FindStation(station.Id);

        StatusText.Text = $"Создана станция «{station.Name}».";
    }
    private bool IsStationAreaFree(
    int x,
    int y,
    uint width,
    uint height)
    {
        foreach (var station in _fireService.Stations)
        {
            double otherX = station.Position.X;
            double otherY = station.Position.Y;

            uint otherWidth = station.Footprint.Width;
            uint otherHeight = station.Footprint.Height;

            bool intersects =
                x < otherX + otherWidth &&
                x + width > otherX &&
                y < otherY + otherHeight &&
                y + height > otherY;

            if (intersects)
                return false;
        }

        return true;
    }

    private void RepairStation_Click(
        object sender,
        RoutedEventArgs e)
    {
        if (StationList.SelectedItem is not FireStation station)
        {
            ShowError("Выбери станцию.");
            return;
        }

        if (!_fireService.RepairStation(station.Id, 0.25))
        {
            ShowError("Не удалось отремонтировать станцию.");
            return;
        }

        RefreshData();
        StatusText.Text = "Станция отремонтирована.";
    }

    private void RemoveStation_Click(
        object sender,
        RoutedEventArgs e)
    {
        if (StationList.SelectedItem is not FireStation station)
        {
            ShowError("Выбери станцию.");
            return;
        }

        if (!_fireService.TryRemoveStation(station.Id))
        {
            ShowError("Не удалось удалить станцию.");
            return;
        }

        RefreshData();
        StatusText.Text = "Станция удалена.";
    }

    private void CreateTeam_Click(
        object sender,
        RoutedEventArgs e)
    {
        if (StationList.SelectedItem is not FireStation station)
        {
            ShowError("Сначала выбери станцию.");
            return;
        }

        if (string.IsNullOrWhiteSpace(TeamNameInput.Text) ||
            string.IsNullOrWhiteSpace(LeaderNameInput.Text))
        {
            ShowError("Укажи название команды и имя командира.");
            return;
        }

        var leader = new Firefighter(
            LeaderNameInput.Text.Trim(),
            FirefighterRank.SquadLeader);

        var team = new RescueTeam(
            TeamNameInput.Text.Trim(),
            new[] { leader });

        if (!_fireService.TryAssignTeam(station.Id, team))
        {
            ShowError("Не удалось создать команду. Проверь вместимость станции.");
            return;
        }

        RefreshData();
        TeamList.SelectedItem = team;

        StatusText.Text = "Команда создана.";
    }

    private void RemoveTeam_Click(
        object sender,
        RoutedEventArgs e)
    {
        if (TeamList.SelectedItem is not RescueTeam team)
        {
            ShowError("Выбери команду.");
            return;
        }

        if (!_fireService.TryRemoveTeam(team.Id))
        {
            ShowError("Команду нельзя удалить: возможно, она на выезде.");
            return;
        }

        RefreshData();
        StatusText.Text = "Команда удалена.";
    }

    private void AddFirefighter_Click(
        object sender,
        RoutedEventArgs e)
    {
        if (TeamList.SelectedItem is not RescueTeam team)
        {
            ShowError("Выбери команду.");
            return;
        }

        if (string.IsNullOrWhiteSpace(FirefighterNameInput.Text))
        {
            ShowError("Введи имя пожарного.");
            return;
        }

        var firefighter = new Firefighter(
            FirefighterNameInput.Text.Trim());

        if (!_fireService.TryAddFirefighterToTeam(
                team.Id,
                firefighter))
        {
            ShowError("Не удалось добавить пожарного.");
            return;
        }

        FirefighterNameInput.Clear();
        RefreshData();

        StatusText.Text = "Пожарный добавлен.";
    }

    private void ToggleDuty_Click(
        object sender,
        RoutedEventArgs e)
    {
        if (FirefighterList.SelectedItem is not Firefighter firefighter)
        {
            ShowError("Выбери пожарного.");
            return;
        }

        if (!_fireService.SetFirefighterDuty(
                firefighter.Id,
                !firefighter.IsOnDuty))
        {
            ShowError("Не удалось изменить дежурство.");
            return;
        }

        RefreshData();
        StatusText.Text = "Дежурство изменено.";
    }

    private void ReportIncident_Click(
        object sender,
        RoutedEventArgs e)
    {
        if (_selectedX is not int x || _selectedY is not int y)
        {
            ShowError("Выбери клетку происшествия на карте.");
            return;
        }

        if (string.IsNullOrWhiteSpace(IncidentNameInput.Text) ||
            SeverityInput.SelectedItem is not ComboBoxItem item ||
            !int.TryParse(item.Content?.ToString(), out int severity))
        {
            ShowError("Проверь название и тяжесть происшествия.");
            return;
        }
        bool alreadyHasIncident = _emergencies.Incidents.Any(incident =>
            incident.Location.X == x &&
            incident.Location.Y == y &&
            incident.Status is EmergencyStatus.Reported
                or EmergencyStatus.InProgress);

        if (alreadyHasIncident)
        {
            ShowError("На этой клетке уже есть активное происшествие.");
            return;
        }

        _emergencies.Report(
            IncidentNameInput.Text.Trim(),
            EmergencyKind.Fire,
            new Position(x, y),
            severity);

        RefreshData();
        StatusText.Text = "Происшествие зарегистрировано.";
    }

    private void ResolveIncident_Click(
        object sender,
        RoutedEventArgs e)
    {
        if (IncidentList.SelectedItem is not EmergencyIncident incident)
        {
            ShowError("Выбери происшествие.");
            return;
        }

        if (!_emergencies.Resolve(incident.Id))
        {
            ShowError("Происшествие нельзя завершить в текущем статусе.");
            return;
        }

        RefreshData();
        StatusText.Text = "Происшествие завершено.";
    }

    private void CancelIncident_Click(
        object sender,
        RoutedEventArgs e)
    {
        if (IncidentList.SelectedItem is not EmergencyIncident incident)
        {
            ShowError("Выбери происшествие.");
            return;
        }

        if (!_emergencies.Cancel(incident.Id))
        {
            ShowError("Не удалось отменить происшествие.");
            return;
        }

        RefreshData();
        StatusText.Text = "Происшествие отменено.";
    }

    private void ShowError(string message)
    {
        MessageBox.Show(
            message,
            "Пожарная служба",
            MessageBoxButton.OK,
            MessageBoxImage.Warning);
    }
}
