using WorldDominion.Contracts;
using WorldDominion.Simulation;

namespace WorldDominion.Simulation.Tests;

public class WorldStateTests
{
    [Fact]
    public void Provinces_know_their_owner_and_countries_their_provinces()
    {
        var world = new WorldState(TestWorld.Create());

        Assert.Equal(TestWorld.Red, world.GetOwner(TestWorld.A));
        Assert.Equal(TestWorld.Blue, world.GetOwner(TestWorld.C));
        Assert.Equal([TestWorld.C, TestWorld.D], world.GetProvincesOf(TestWorld.Blue).Select(province => province.Id));
    }

    [Fact]
    public void Order_does_not_depend_on_the_input()
    {
        var data = TestWorld.Create();
        var world = new WorldState(data with
        {
            Countries = [.. data.Countries.Reverse()],
            Provinces = [.. data.Provinces.Reverse()],
        });

        Assert.Equal([TestWorld.Blue, TestWorld.Red], world.Countries.Select(country => country.Id));
        Assert.Equal([TestWorld.A, TestWorld.B, TestWorld.C, TestWorld.D], world.Provinces.Select(province => province.Id));
    }

    [Fact]
    public void Latest_ownership_before_the_start_counts()
    {
        var data = TestWorld.Create();
        var world = new WorldState(data with
        {
            StartTime = new GameTime(100),
            Ownerships =
            [
                .. data.Ownerships,
                new(TestWorld.A, TestWorld.Blue, new GameTime(100)),
                new(TestWorld.B, TestWorld.Blue, new GameTime(101)),
            ],
        });

        Assert.Equal(TestWorld.Blue, world.GetOwner(TestWorld.A));
        Assert.Equal(TestWorld.Red, world.GetOwner(TestWorld.B));
    }

    [Fact]
    public void Contradictory_data_is_rejected()
    {
        var data = TestWorld.Create();

        Assert.Throws<ArgumentException>(() => new WorldState(data with { Ownerships = [.. data.Ownerships.Skip(1)] }));
        Assert.Throws<ArgumentException>(() => new WorldState(data with { Countries = [data.Countries[0]] }));
    }

    [Fact]
    public void Unknown_ids_are_reported()
    {
        var world = new WorldState(TestWorld.Create());

        Assert.Throws<ArgumentException>(() => world.GetOwner(new ProvinceId("province.x")));
        Assert.Throws<ArgumentException>(() => world.GetCountry(new CountryId("country.x")));
        Assert.Throws<ArgumentException>(() => world.GetProvincesOf(new CountryId("country.x")));
    }
}
