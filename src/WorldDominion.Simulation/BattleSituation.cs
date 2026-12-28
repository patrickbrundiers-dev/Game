using WorldDominion.Contracts;

namespace WorldDominion.Simulation;

/// <summary>
/// The circumstances of a battle that tactics can use. Every tactic only works in its own situation, so it rewards troops that
/// are put together and led accordingly. The forecast of a battle and the battle itself use the same calculation.
/// </summary>
/// <param name="IsAtSea">Whether ships fight.</param>
/// <param name="IsMixed">Whether at least two classes of land troops attack together.</param>
/// <param name="FurtherDirections">From how many provinces besides the first one the attack comes.</param>
/// <param name="IsOutnumbered">Whether the defenders are fewer than the attackers.</param>
internal readonly record struct BattleSituation(bool IsAtSea, bool IsMixed, int FurtherDirections, bool IsOutnumbered)
{
    /// <summary>More directions than this bring no further advantage.</summary>
    public const int MostDirections = 3;

    /// <summary>More squadrons than this in a pack get in each other's way.</summary>
    public const int MostPack = 5;

    /// <summary>Looks at a battle. Reserves count as well.</summary>
    /// <param name="isAtSea">Whether ships fight.</param>
    /// <param name="attackers">All attackers, at least one.</param>
    /// <param name="defenders">How many divisions defend.</param>
    public static BattleSituation Of(bool isAtSea, List<Division> attackers, int defenders)
    {
        if (isAtSea)
        {
            return new(true, false, 0, false);
        }

        var first = attackers[0].Type.Class;
        return new(
            false,
            attackers.Exists(division => division.Type.Class != first),
            Math.Min(MostDirections, CountDirections(attackers) - 1),
            defenders < attackers.Count);
    }

    /// <summary>From how many places divisions attack. This runs for every planned attack, so it needs no memory.</summary>
    public static int CountDirections(List<Division> attackers)
    {
        var directions = 0;
        for (var i = 0; i < attackers.Count; i++)
        {
            var earlier = 0;
            while (attackers[earlier].Location != attackers[i].Location)
            {
                earlier++;
            }

            directions += earlier == i ? 1 : 0;
        }

        return directions;
    }

    /// <summary>What the tactics of an attacker add to its power here, in percent.</summary>
    /// <param name="division">One of the attackers.</param>
    /// <param name="side">All of them.</param>
    public int GetAttackBonus(Division division, List<Division> side) => IsAtSea
        ? GetPackBonus(division, side)
        : (IsMixed ? GetBonus(division, ResearchEffectKind.CombinedArms) : 0)
            + (FurtherDirections * GetBonus(division, ResearchEffectKind.Encirclement));

    /// <summary>The same for a defender.</summary>
    public int GetDefenseBonus(Division division, List<Division> side) => IsAtSea
        ? GetPackBonus(division, side)
        : IsOutnumbered ? GetBonus(division, ResearchEffectKind.Outnumbered) : 0;

    private static int GetPackBonus(Division division, List<Division> side) =>
        Math.Min(MostPack, side.Count(other => other.Owner == division.Owner) - 1) * GetBonus(division, ResearchEffectKind.Pack);

    private static int GetBonus(Division division, ResearchEffectKind kind) => division.Research.GetPercent(kind) - 100;
}
