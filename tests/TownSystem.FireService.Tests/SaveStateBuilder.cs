using System.Text.Json.Nodes;

namespace TownSystem.FireService.Tests;

/// <summary>
/// Помощник для сборки JSON-состояния пожарной службы в тестах сохранения.
/// </summary>
internal static class SaveStateBuilder
{
    public static JsonObject CreateValid() => new()
    {
        ["stations"] = new JsonArray(),
        ["teams"] = new JsonArray(),
        ["activeAssignments"] = new JsonArray(),
        ["pendingEmergencies"] = new JsonArray(),
        ["nextEmergencyOrder"] = 0L
    };

    public static JsonObject Station(
        string id,
        string name = "Пожарная станция",
        double x = 0,
        double y = 0,
        uint width = 2,
        uint height = 2,
        uint capacity = 10,
        uint floors = 1,
        double wear = 0) => new()
        {
            ["id"] = id,
            ["name"] = name,
            ["x"] = x,
            ["y"] = y,
            ["width"] = width,
            ["height"] = height,
            ["capacity"] = capacity,
            ["floors"] = floors,
            ["wear"] = wear
        };

    public static JsonObject Team(
        string id,
        JsonObject[]? members = null,
        string name = "Команда",
        string? stationId = null,
        string status = "Available") => new()
        {
            ["id"] = id,
            ["name"] = name,
            ["stationId"] = stationId,
            ["status"] = status,
            ["members"] = new JsonArray(members ?? Array.Empty<JsonObject>())
        };

    public static JsonObject Member(
        string id,
        string name = "Пожарный",
        string rank = "Firefighter",
        int experienceYears = 0,
        bool isOnDuty = true) => new()
        {
            ["id"] = id,
            ["name"] = name,
            ["rank"] = rank,
            ["experienceYears"] = experienceYears,
            ["isOnDuty"] = isOnDuty
        };

    public static JsonObject Assignment(string emergencyId, string teamId) => new()
    {
        ["emergencyId"] = emergencyId,
        ["teamId"] = teamId
    };

    public static JsonObject Pending(
        string emergencyId,
        string kind = "Fire",
        double x = 0,
        double y = 0,
        int severity = 3,
        string? subjectId = null,
        long order = 0) => new()
        {
            ["emergencyId"] = emergencyId,
            ["kind"] = kind,
            ["x"] = x,
            ["y"] = y,
            ["severity"] = severity,
            ["subjectId"] = subjectId,
            ["order"] = order
        };
}