using TownSystem.FireService.Models;
using TownSystem.SharedLib.Core;

namespace TownSystem.FireService.Tests;

public sealed class RescueTeamTests
{
    [Fact]
    public void Constructor_SetsInitialState()
    {
        var id = EntityId.New();
        var firefighter = new Firefighter("Иван");

        var team = new RescueTeam(
            "Команда 1",
            new[] { firefighter },
            id);

        Assert.Equal(id, team.Id);
        Assert.Equal("Команда 1", team.Name);
        Assert.Equal(RescueTeamStatus.Available, team.Status);
        Assert.Null(team.StationId);
        Assert.Same(firefighter, Assert.Single(team.Members));
        Assert.True(team.IsAvailable);
        Assert.Equal(1, team.AvailableMemberCount);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Constructor_InvalidName_Throws(string? name)
    {
        Assert.Throws<ArgumentException>(() =>
            new RescueTeam(
                name!,
                new[] { new Firefighter("Иван") }));
    }

    [Fact]
    public void Constructor_NullMembers_Throws()
    {
        Assert.Throws<ArgumentNullException>(
            () => new RescueTeam("Команда", null!));
    }

    [Fact]
    public void Constructor_EmptyMembers_Throws()
    {
        Assert.Throws<ArgumentException>(() =>
            new RescueTeam("Команда", Array.Empty<Firefighter>()));
    }

    [Fact]
    public void Constructor_NullMember_Throws()
    {
        Assert.Throws<ArgumentException>(() =>
            new RescueTeam(
                "Команда",
                new Firefighter[] { null! }));
    }

    [Fact]
    public void Constructor_DuplicateMember_Throws()
    {
        var firefighter = new Firefighter("Иван");

        Assert.Throws<ArgumentException>(() =>
            new RescueTeam(
                "Команда",
                new[] { firefighter, firefighter }));
    }

    [Fact]
    public void MembersList_IsReadOnly()
    {
        var team = TestWorld.CreateTeam();
        var collection = (ICollection<Firefighter>)team.Members;

        Assert.Throws<NotSupportedException>(
            () => collection.Add(new Firefighter("Новый")));
    }

    [Fact]
    public void IsAvailable_FalseWhenMemberOffDuty()
    {
        var team = new RescueTeam(
            "Команда",
            new[]
            {
                new Firefighter("Иван", isOnDuty: false),
                new Firefighter("Пётр")
            });

        Assert.False(team.IsAvailable);
        Assert.Equal(1, team.AvailableMemberCount);
    }
}
