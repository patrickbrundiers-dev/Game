using WorldDominion.Contracts;

namespace WorldDominion.Simulation;

/// <summary>
/// Decides for the computer's countries whether they need nuclear weapons, how many, and when they use them. Whoever has a
/// protector or no opponent does without them. They are used where nobody can answer and the war has lasted long, but only before the
/// order after the great war. From then on they are the last resort, and the answer to such weapons.
/// </summary>
internal sealed class AiNuclear(GameState state, SurrenderSystem surrender, WorldOrder? order, Func<GameCommand, CommandResult> execute)
{
    private const int PlanDays = 30;
    private const long HoursPerDay = 24;

    /// <summary>Whoever is disliked this much is an opponent.</summary>
    private const int HostilePoints = -40;

    /// <summary>Shares of the work in peace and in war.</summary>
    private const int PeacePercent = 6;
    private const int WarPercent = 10;

    /// <summary>A country wants at least the first number, and no more than the second, whatever the others have.</summary>
    private const int LeastArsenal = 20;
    private const int MostArsenal = 400;

    /// <summary>Upkeep may take this share of the work.</summary>
    private const int UpkeepPercent = 4;

    /// <summary>Without any opponent an arsenal shrinks by one part in so many every month.</summary>
    private const int ScrapShare = 40;

    /// <summary>A war without an end in sight, after so many days.</summary>
    private const int LongWarDays = 2 * 365;

    /// <summary>Percent on the way to a surrender from which on nothing else is left.</summary>
    private const int DesperatePercent = 70;

    /// <summary>For so many days a country goes on answering a strike.</summary>
    private const int AnswerDays = 180;

    private const int WarheadsPerMonth = 2;
    private const int DesperateWarheads = 20;
    private const int WarheadsPerTarget = 2;

    public void Act(CountryId country, int index)
    {
        if (((state.Now.HoursSinceStart / HoursPerDay) + index) % PlanDays != 0 || !state.IsAlive(country))
        {
            return;
        }

        var force = state.Nuclear.Forces[index];
        if (force.Warheads > 0 || force.Percent > 0 || NuclearRules.CheckProgram(state, country) == CommandResult.Accepted)
        {
            Plan(country, index, force);
            if (force.Warheads > 0)
            {
                ConsiderStrike(country, index);
            }
        }
    }

    private void Plan(CountryId country, int index, NuclearForce force)
    {
        var wanted = GetWantedArsenal(country, index);
        var isAtWar = state.EnemiesOf(country).Any();
        var percent = force.Warheads >= wanted || NuclearRules.CheckProgram(state, country) != CommandResult.Accepted ? 0
            : isAtWar ? WarPercent : PeacePercent;
        if (percent != force.Percent)
        {
            execute(new SetNuclearProgram(country, percent));
        }

        if (!isAtWar && force.Warheads > Math.Max(LeastArsenal, wanted * 5 / 4))
        {
            execute(new ScrapWarheads(country, Math.Max(1, force.Warheads / ScrapShare)));
        }
    }

    /// <summary>As many as the strongest opponent has, if the country can afford them.</summary>
    private int GetWantedArsenal(CountryId country, int index)
    {
        var board = new RelationBoard(state, order);
        var isGreat = state.GreatPowers(order).Contains(index);
        var (hasOpponent, strongest) = (state.EnemiesOf(country).Any(), 0);
        for (var other = 0; other < state.Nuclear.Forces.Length; other++)
        {
            var isOpponent = other != index && board.IsAlive(state.World.Countries[other].Id) && board.GetPoints(index, other) <= HostilePoints;
            if (isOpponent && (isGreat || state.Nuclear.Forces[other].Warheads > 0))
            {
                (hasOpponent, strongest) = (true, Math.Max(strongest, state.Nuclear.Forces[other].Warheads));
            }
        }

        if (!hasOpponent && !(isGreat && state.Nuclear.Forces.Any(force => force.Country != country && force.Warheads > 0)))
        {
            return 0;
        }

        // Whoever is protected by the weapons of a friend does not need any of its own.
        if (!isGreat && state.AlliesOf(country).Any(ally => state.Nuclear.Forces[state.World.IndexOf(ally)].Warheads >= NuclearRules.Deterrent))
        {
            return 0;
        }

        var work = state.Industry[index].Output * EconomySystem.StatePercent(state.Economies[index].Mode) / 100;
        var affordable = work * UpkeepPercent / 100 / NuclearRules.UpkeepPerWarhead;
        return affordable < LeastArsenal ? 0 : (int)Math.Min(affordable, Math.Clamp(strongest * 5 / 4, LeastArsenal, MostArsenal));
    }

    private void ConsiderStrike(CountryId country, int index)
    {
        var lost = surrender.GetPercent(country);
        foreach (var enemy in state.EnemiesOf(country).ToArray())
        {
            var isAnswer = state.Memories.Find(index, state.World.IndexOf(enemy), MemoryKind.Devastated) is { } since
                && state.Now.HoursSinceStart - since.HoursSinceStart < AnswerDays * HoursPerDay;
            var isDesperate = lost >= DesperatePercent;
            var isUnpunished = (order is null || state.Now < order.From) && HasLasted(country, enemy)
                && NuclearRules.GetDeterrence(state, enemy, country).Warheads == 0;
            if (!isAnswer && !isDesperate && !isUnpunished)
            {
                continue;
            }

            var ready = Math.Min(state.Nuclear.Forces[index].Warheads, isAnswer || isDesperate ? DesperateWarheads : WarheadsPerMonth);
            var perTarget = isAnswer || isDesperate ? WarheadsPerTarget : 1;
            foreach (var target in NuclearRules.FindTargets(state, country, enemy).Take((ready + perTarget - 1) / perTarget).ToArray())
            {
                var warheads = Math.Min(perTarget, state.Nuclear.Forces[index].Warheads);
                if (warheads == 0 || !state.IsAtWar(country, enemy))
                {
                    return;
                }

                execute(new LaunchNuclearStrike(country, state.World.Provinces[target].Id, warheads));
            }

            return;
        }
    }

    private bool HasLasted(CountryId country, CountryId enemy) => state.Relations.Wars.Any(war =>
        ((war.First == country && war.Second == enemy) || (war.First == enemy && war.Second == country))
        && state.Now.HoursSinceStart - war.Since.HoursSinceStart >= LongWarDays * HoursPerDay);
}
