using System.Text.Json.Nodes;

using TownSystem.SharedLib.Persistence;
using TownSystem.SharedLib.Simulation;

namespace TownSystem.SharedLib.Tests;

public sealed class SaveServiceTests
{
    private sealed class CounterModule(string name, string saveKey) : ISimulationModule, ISaveable
    {
        public string Name { get; } = name;
        public string SaveKey { get; } = saveKey;
        public int Value { get; set; }

        public void Initialize(IWorld world) { }
        public void Tick(TickContext context) => Value++;

        public JsonNode Save() => new JsonObject { ["value"] = Value };
        public void Load(JsonNode state) => Value = state.AsObject()["value"]!.GetValue<int>();
    }

    [Fact]
    public void SaveAndLoadJson_RestoresClockAndModuleState()
    {
        World world1 = new();
        CounterModule mod1 = new("Counter", "counter") { Value = 42 };
        world1.RegisterModule(mod1);
        world1.Start();
        world1.Clock.Now = new DateTime(2027, 5, 10, 14, 30, 0);

        string json = SaveService.SaveToJson(world1);

        World world2 = new();
        CounterModule mod2 = new("Counter", "counter") { Value = 0 };
        world2.RegisterModule(mod2);
        world2.Start();

        SaveService.LoadFromJson(world2, json);

        Assert.Equal(new DateTime(2027, 5, 10, 14, 30, 0), world2.Clock.Now);
        Assert.Equal(42, mod2.Value);
    }

    [Fact]
    public void SaveAndLoadFile_RoundTripsToDisk()
    {
        string tempFile = Path.Combine(Path.GetTempPath(), $"townsystem_save_{Guid.NewGuid():N}.json");
        try
        {
            World world1 = new();
            CounterModule mod1 = new("Counter", "counter") { Value = 99 };
            world1.RegisterModule(mod1);
            world1.Start();

            SaveService.SaveToFile(world1, tempFile);
            Assert.True(File.Exists(tempFile));

            World world2 = new();
            CounterModule mod2 = new("Counter", "counter");
            world2.RegisterModule(mod2);
            world2.Start();

            SaveService.LoadFromFile(world2, tempFile);
            Assert.Equal(99, mod2.Value);
        }
        finally
        {
            if (File.Exists(tempFile))
            {
                File.Delete(tempFile);
            }
        }
    }

    [Fact]
    public void SaveToJson_ThrowsOnDuplicateSaveKey()
    {
        World world = new();
        world.RegisterModule(new CounterModule("First", "dup"));
        world.RegisterModule(new CounterModule("Second", "dup"));
        world.Start();

        Assert.Throws<InvalidOperationException>(() => SaveService.SaveToJson(world));
    }

    [Fact]
    public void LoadFromJson_ThrowsOnUnsupportedVersionOrEmptyPayload()
    {
        World world = new();
        world.Start();

        Assert.Throws<InvalidDataException>(() => SaveService.LoadFromJson(world, "null"));
        Assert.Throws<InvalidDataException>(() =>
            SaveService.LoadFromJson(world, """{"version": 999, "simTime": "2026-01-01T00:00:00", "modules": {}}"""));
    }
}