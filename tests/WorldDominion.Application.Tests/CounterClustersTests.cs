using WorldDominion.Application.Map;

namespace WorldDominion.Application.Tests;

public class CounterClustersTests
{
    [Fact]
    public void Close_counters_of_the_same_kind_are_joined()
    {
        var groups = CounterClusters.Join([("red", 0.0, 0.0), ("red", 30, 10), ("blue", 10, 5), ("red", 200, 0)], 50, 40);

        Assert.Equal([[0, 1], [2], [3]], groups);
    }

    [Fact]
    public void Counters_that_only_touch_in_one_direction_stay_apart()
    {
        var groups = CounterClusters.Join([(1, 0.0, 0.0), (1, 0, 40), (1, 50, 0)], 50, 40);

        Assert.Equal(3, groups.Count);
    }

    [Fact]
    public void Later_counters_are_measured_against_the_place_of_the_group()
    {
        // The third one is close to the second, but the group is shown at the first.
        var groups = CounterClusters.Join([(1, 0.0, 0.0), (1, 40, 0), (1, 80, 0)], 50, 40);

        Assert.Equal([[0, 1], [2]], groups);
    }

    [Fact]
    public void Nothing_is_lost_and_groups_never_overlap()
    {
        var random = new Random(1936);
        var counters = Enumerable.Range(0, 800)
            .Select(_ => (random.Next(5), random.NextDouble() * 1600, random.NextDouble() * 900)).ToArray();

        var groups = CounterClusters.Join(counters, 68, 48);

        Assert.Equal(Enumerable.Range(0, 800), groups.SelectMany(group => group).Order());
        foreach (var kind in groups.GroupBy(group => counters[group[0]].Item1))
        {
            var places = kind.Select(group => counters[group[0]]).ToArray();
            for (var i = 0; i < places.Length; i++)
            {
                Assert.DoesNotContain(places.Skip(i + 1), other =>
                    Math.Abs(other.Item2 - places[i].Item2) < 68 && Math.Abs(other.Item3 - places[i].Item3) < 48);
            }
        }
    }
}
