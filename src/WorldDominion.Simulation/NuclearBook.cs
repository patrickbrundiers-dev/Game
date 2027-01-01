using WorldDominion.Contracts;

namespace WorldDominion.Simulation;

/// <summary>All nuclear weapons in the world and what they left behind. Countries and provinces are given by their numbers.</summary>
internal sealed class NuclearBook(WorldState world)
{
    /// <summary>As long as there is less soot, nobody notices it.</summary>
    private const int LeastSoot = 50_000;

    /// <summary>Share of the industry in percent that fails when there is as much soot as possible.</summary>
    private const int MostLossOfOutput = 60;

    public NuclearForce[] Forces { get; } = [.. world.Countries.Select(country => new NuclearForce(country.Id))];

    /// <summary>Contamination of every province in thousandths.</summary>
    public int[] Fallout { get; } = new int[world.Provinces.Count];

    /// <summary>See <see cref="NuclearSnapshot.Soot"/>. Whoever changes it has to call <see cref="IndustryMap.Forget"/>.</summary>
    public int Soot { get; set; }

    /// <summary>How much the soot hurts harvests and factories, from 0 to 1000.</summary>
    public int Winter => (int)(Math.Max(0L, Soot - LeastSoot) * Catalog.Unit / (NuclearSnapshot.FullSoot - LeastSoot));

    /// <summary>What the soot leaves of the industry, in thousandths.</summary>
    public int Output => Catalog.Unit - (Winter * MostLossOfOutput / 100);

    /// <summary>Whether a country has anything to do with nuclear weapons.</summary>
    public bool HasForce(int country) => Forces[country] != new NuclearForce(world.Countries[country].Id);

    /// <summary>Takes everything away from a country.</summary>
    public void Forget(int country) => Forces[country] = new NuclearForce(world.Countries[country].Id);

    /// <summary>Everything that has to be saved, or null if there is nothing.</summary>
    public NuclearSnapshot? ToSnapshot()
    {
        NuclearForce[] forces = [.. Forces.Where((_, country) => HasForce(country))];
        ProvinceFallout[] fallout = [.. world.Provinces.Select((province, i) => new ProvinceFallout(province.Id, Fallout[i])).Where(entry => entry.Permille > 0)];
        return forces.Length == 0 && fallout.Length == 0 && Soot == 0 ? null : new(forces, fallout, Soot);
    }
}
