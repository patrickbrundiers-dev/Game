using WorldDominion.Contracts;

namespace WorldDominion.Simulation;

/// <summary>
/// Hands provinces over on the days that the scenario plans, for example after a plebiscite. If the province was lost or conquered
/// in the meantime, or the new owner no longer exists or is at war with the old one, nothing happens.
/// </summary>
internal sealed class TransferSystem : ISimulationSystem
{
    private const int HoursPerDay = 24;

    private readonly GameState _state;
    private readonly Plan[] _plans;

    public TransferSystem(GameState state, WorldData scenario)
    {
        _state = state;
        _plans = [.. scenario.Ownerships.GroupBy(entry => entry.Province).Where(entries => entries.Count() > 1)
            .SelectMany(entries =>
            {
                var ordered = entries.OrderBy(entry => entry.ValidFrom).ToArray();
                return ordered.Skip(1).Zip(ordered, (next, last) =>
                    new Plan(state.World.IndexOf(next.Province), last.Country, next.Country, next.ValidFrom));
            })
            .Where(plan => plan.Day > scenario.StartTime)
            .OrderBy(plan => plan.Day).ThenBy(plan => plan.Province)];
    }

    public void Tick(GameTime time)
    {
        if (time.HoursSinceStart % HoursPerDay != 0)
        {
            return;
        }

        foreach (var plan in _plans)
        {
            if (time >= plan.Day && time.HoursSinceStart < plan.Day.HoursSinceStart + HoursPerDay
                && _state.World.GetOwner(plan.Province) == plan.From
                && _state.World.GetController(plan.Province) == plan.From
                && _state.IsAlive(plan.To)
                && !_state.IsAtWar(plan.From, plan.To))
            {
                Transfer(plan);
            }
        }
    }

    private void Transfer(Plan plan)
    {
        _state.SetController(plan.Province, plan.To);
        _state.SetOwner(plan.Province, plan.To);
        _state.Report(new ProvinceTransferred(_state.Now, _state.World.Provinces[plan.Province].Id, plan.From, plan.To));
        if (!_state.IsAlive(plan.From))
        {
            _state.Relations.Forget(plan.From);
            _state.ForgetAllSupply();
        }

        Settlement.Settle(_state);
    }

    private sealed record Plan(int Province, CountryId From, CountryId To, GameTime Day);
}
