using WorldDominion.Contracts;

namespace WorldDominion.Simulation;

/// <summary>Lets divisions recover while they do not fight, and wears down those that are cut off from supplies.
/// Troops on transports carry what they need, but find no rest.</summary>
internal sealed class ConditionSystem(GameState state) : ISimulationSystem
{
    /// <summary>About ten days from exhausted to fresh.</summary>
    private const int RecoveryPerHour = 40;

    private const int HungerPerHour = 40;

    /// <summary>A division that is cut off lasts about three weeks.</summary>
    private const int LossWithoutSupply = 20;

    private readonly List<Division> _lost = [];

    public void Tick(GameTime time)
    {
        _lost.Clear();
        foreach (var division in state.Divisions)
        {
            if (division.IsRetreating || state.IsAtSea(division))
            {
                continue;
            }

            var supply = state.GetSupply(division);
            if (supply == 0)
            {
                division.Organisation = Math.Max(0, division.Organisation - HungerPerHour);
                division.Strength -= LossWithoutSupply;
                if (division.Strength <= 0)
                {
                    _lost.Add(division);
                }
            }
            else if (!division.IsFighting)
            {
                var weather = division.Type.IsLand ? state.Land.GetWeather(division.Location, state.Now) : null;
                var recovery = RecoveryPerHour * supply / 100 * division.Recovery / 100 * (weather?.RecoveryPercent ?? 100) / 100 / (division.Path.Count > 0 ? 2 : 1);
                division.Organisation = Math.Min(DivisionCondition.Full, division.Organisation + recovery);
            }
        }

        foreach (var division in _lost)
        {
            state.Destroy(division);
        }
    }
}
