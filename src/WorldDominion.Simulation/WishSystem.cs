using WorldDominion.Contracts;

namespace WorldDominion.Simulation;

/// <summary>Watches over the agreements of allies: who keeps them, who does not, and when they end.</summary>
internal sealed class WishSystem(GameState state) : ISimulationSystem
{
    private const int HoursPerDay = 24;

    public void Tick(GameTime time)
    {
        if (time.HoursSinceStart % HoursPerDay != 0 || state.Wishes.All.Count == 0)
        {
            return;
        }

        foreach (var wish in state.Wishes.All.ToArray())
        {
            if (!state.IsAllied(wish.From, wish.To))
            {
                // Whatever has been built remains, and the waiting time does not matter any more.
                if (wish.IsBinding || wish.State == WishState.Pending)
                {
                    WishRules.End(state, wish, WishEnd.Pointless);
                }
                else
                {
                    state.Wishes.Remove(wish);
                }
            }
            else if (wish is { Kind: WishKind.Landing, State: WishState.Granted })
            {
                FollowLanding(wish);
            }
            else if (wish is { Kind: WishKind.Arms, State: WishState.Granted }
                && !(state.Relations.FindSupport(wish.To, wish.From) is { } support && support.ArmsPercent >= wish.Percent))
            {
                WishRules.Break(state, wish, wish.To);
            }
            else if (time >= wish.Until)
            {
                Finish(wish);
            }
        }
    }

    private void Finish(AllyWish wish)
    {
        if (wish.State == WishState.Pending)
        {
            WishRules.Lapse(state, wish);
        }
        else if (wish.IsBinding)
        {
            WishRules.End(state, wish, WishEnd.Fulfilled);
        }
        else
        {
            state.Wishes.Remove(wish);
        }
    }

    private void FollowLanding(AllyWish wish)
    {
        var target = state.World.IndexOf(wish.Province!.Value);
        var now = wish with { HasFromCome = wish.HasFromCome || IsComing(wish.From, target), HasToCome = wish.HasToCome || IsComing(wish.To, target) };
        if (now != wish)
        {
            state.Wishes.Set(now);
        }

        var hasBoth = now.HasFromCome && now.HasToCome;
        if (state.IsFriendly(now.From, target))
        {
            if (hasBoth)
            {
                state.Memories.Add(new Memory(now.From, now.To, MemoryKind.Favoured, state.Now));
                state.Memories.Add(new Memory(now.To, now.From, MemoryKind.Favoured, state.Now));
            }

            WishRules.End(state, now, hasBoth ? WishEnd.Fulfilled : WishEnd.Pointless);
        }
        else if (!state.IsAtWar(now.From, state.World.GetController(target)) || !state.IsAtWar(now.To, state.World.GetController(target)))
        {
            WishRules.End(state, now, WishEnd.Pointless);
        }
        else if (state.Now >= now.Until)
        {
            // Whoever fights alone on the beach does not forget who stayed at home.
            if (now.HasFromCome != now.HasToCome)
            {
                WishRules.Break(state, now, now.HasFromCome ? now.To : now.From);
            }
            else
            {
                WishRules.End(state, now, hasBoth ? WishEnd.Fulfilled : WishEnd.Lapsed);
            }
        }
        else if (now.Start!.Value.HoursSinceStart - state.Now.HoursSinceStart is <= AllyWish.ReminderDays * HoursPerDay and > (AllyWish.ReminderDays - 1) * HoursPerDay)
        {
            state.Report(new LandingNear(state.Now, now));
        }
    }

    private bool IsComing(CountryId country, int target) => state.ArmyOf(country).Any(division =>
        division.Type.IsLand && !division.IsRetreating && (division.Path.Count > 0 ? division.Path.Last() : division.Location) == target);
}
