using TownSystem.FireService.Models;
using TownSystem.SharedLib.Core;

namespace TownSystem.FireService.Tests;

public sealed class FirefighterTests
{
    [Fact]
    public void Constructor_SetsDefaults()
    {
        var firefighter = new Firefighter("Иван Петров");

        Assert.Equal("Иван Петров", firefighter.Name);
        Assert.NotEqual(Guid.Empty, firefighter.Id.Value);
        Assert.Equal(FirefighterRank.Firefighter, firefighter.Rank);
        Assert.Equal(0, firefighter.ExperienceYears);
        Assert.True(firefighter.IsOnDuty);
        Assert.True(firefighter.IsAvailable);
    }

    [Fact]
    public void Constructor_CustomValues()
    {
        var id = EntityId.New();

        var firefighter = new Firefighter(
            "Пётр Сидоров",
            FirefighterRank.SquadLeader,
            experienceYears: 7,
            isOnDuty: false,
            id: id);

        Assert.Equal(id, firefighter.Id);
        Assert.Equal(FirefighterRank.SquadLeader, firefighter.Rank);
        Assert.Equal(7, firefighter.ExperienceYears);
        Assert.False(firefighter.IsOnDuty);
        Assert.False(firefighter.IsAvailable);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Constructor_InvalidName_Throws(string? name)
    {
        Assert.Throws<ArgumentException>(
            () => new Firefighter(name!));
    }

    [Fact]
    public void Constructor_NegativeExperience_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => new Firefighter("Иван", experienceYears: -1));
    }

    [Fact]
    public void Constructor_InvalidRank_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => new Firefighter("Иван", (FirefighterRank)42));
    }

    [Theory]
    [InlineData(FirefighterRank.Firefighter, "Пожарный")]
    [InlineData(FirefighterRank.SeniorFirefighter, "Старший пожарный")]
    [InlineData(FirefighterRank.SquadLeader, "Командир отделения")]
    [InlineData(FirefighterRank.ShiftSupervisor, "Начальник караула")]
    public void RankDisplayName_ReturnsLocalized(
        FirefighterRank rank,
        string expected)
    {
        var firefighter = new Firefighter("Иван", rank);

        Assert.Equal(expected, firefighter.RankDisplayName);
    }

    [Fact]
    public void Constructor_OffDuty_IsNotAvailable()
    {
        var firefighter = new Firefighter(
            "Иван",
            isOnDuty: false);

        Assert.False(firefighter.IsOnDuty);
        Assert.False(firefighter.IsAvailable);
    }
}
