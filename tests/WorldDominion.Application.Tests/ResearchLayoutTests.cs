using WorldDominion.Application.Research;
using WorldDominion.Contracts;

namespace WorldDominion.Application.Tests;

public sealed class ResearchLayoutTests
{
    [Fact]
    public void Requirements_stand_further_left_and_nothing_overlaps()
    {
        var layout = new ResearchLayout(
        [
            Technology("a", 1930, ResearchBranch.Industry),
            Technology("b", 1931, ResearchBranch.Industry),
            Technology("c", 1932, ResearchBranch.Industry),
            Technology("d", 1932, ResearchBranch.Navy, "a"),
            Technology("e", 1940, ResearchBranch.Industry, "b", "c"),
        ]);

        Assert.Equal([(0, 0), (0, 1), (1, 0), (1, 2), (2, 0)], layout.Places.Select(place => (place.Column, place.Row)));
        Assert.Equal([new(1930, 1931), new(1932, 1932), new(1940, 1940)], layout.Columns);
        Assert.Equal([new(ResearchBranch.Industry, 0, 2), new(ResearchBranch.Navy, 2, 1)], layout.Bands);
    }

    [Fact]
    public void A_chain_stays_in_its_row()
    {
        var layout = new ResearchLayout(
        [
            Technology("a", 1930, ResearchBranch.Armor),
            Technology("b", 1930, ResearchBranch.Armor),
            Technology("c", 1935, ResearchBranch.Armor, "b"),
        ]);

        Assert.Equal(1, layout.Places[2].Row);
    }

    [Fact]
    public void National_technologies_have_a_band_of_their_own_at_the_top()
    {
        var layout = new ResearchLayout(
        [
            Technology("a", 1930, ResearchBranch.Armor),
            Technology("b", 1931, ResearchBranch.Armor, "a") with { IsNational = true },
        ]);

        Assert.Equal([1, 0], layout.Places.Select(place => place.Row));
        Assert.Equal([new(null, 0, 1), new(ResearchBranch.Armor, 1, 1)], layout.Bands);
        Assert.False(ResearchLayout.AreTogether(layout.Places[0].Technology, layout.Places[1].Technology));
    }

    [Fact]
    public void Tactics_of_a_country_stand_with_all_other_tactics()
    {
        var layout = new ResearchLayout(
        [
            Technology("a", 1930, ResearchBranch.Tactics),
            Technology("b", 1935, ResearchBranch.Tactics, "a") with { IsNational = true },
            Technology("c", 1935, ResearchBranch.Industry),
        ]);

        Assert.Equal([new(ResearchBranch.Tactics, 0, 1), new(ResearchBranch.Industry, 1, 1)], layout.Bands);
        Assert.True(ResearchLayout.AreTogether(layout.Places[0].Technology, layout.Places[1].Technology));
    }

    [Fact]
    public void An_empty_tree_has_no_places()
    {
        var layout = new ResearchLayout([]);

        Assert.Empty(layout.Places);
        Assert.Empty(layout.Bands);
    }

    private static TechnologyDefinition Technology(string name, int year, ResearchBranch branch, params string[] requires) => new(
        new($"tech.{name}"), name, string.Empty, branch, year, 1, [.. requires.Select(required => new TechnologyId($"tech.{required}"))], [], []);
}
