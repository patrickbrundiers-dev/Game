using WorldDominion.Contracts;

namespace WorldDominion.Simulation;

/// <summary>
/// Building, using and fearing nuclear weapons. What a country can do with them follows from its technologies, not from who it is.
/// </summary>
internal static class NuclearRules
{
    /// <summary>The plants for the material, in thousandths of a factory day. Only then can the first warhead be made.</summary>
    public const long PlantWork = 2000L * Catalog.Unit;

    /// <summary>Another warhead.</summary>
    public const long WarheadWork = 120L * Catalog.Unit;

    /// <summary>What a ready warhead needs per day, with its missiles, crews and guards.</summary>
    public const long UpkeepPerWarhead = 30;

    /// <summary>People killed at once by one of the first warheads, in thousandths of a person.</summary>
    private const long DeadPerWarhead = 100_000L * Catalog.Unit;

    /// <summary>However strong a warhead is, it kills no more than this share of a province.</summary>
    private const int MostDeadPercent = 25;

    /// <summary>What one of the first warheads does to factories, soil and sky. Stronger ones do more in proportion.</summary>
    private const int DamagePerWarhead = 200;
    private const int MostDamage = 900;
    private const int FalloutPerWarhead = 150;
    private const int SootPerWarhead = 2000;

    /// <summary>In a province with more inhabitants than this, in thousandths of a person, a warhead reaches only a part of the factories and of the soil.</summary>
    private const long PeopleInReach = 2_000_000L * Catalog.Unit;

    /// <summary>Strength and order that troops in the province keep.</summary>
    private const int SurvivingTroopsPercent = 60;
    private const int LowestStrength = DivisionCondition.Full / 20;

    /// <summary>From here on harvests fail everywhere.</summary>
    private const int WinterSoot = 100_000;

    /// <summary>One of the first warheads brings a country with so many inhabitants, in thousands, this much closer to giving up.</summary>
    private const int ShockPerWarhead = 10;
    private const long UsualPopulation = 80_000;

    /// <summary>Even missiles that nobody can find and a perfect shield are never certain.</summary>
    private const int MostSecondStrike = 95;
    private const int MostInterception = 90;

    /// <summary>Enemy fighters stop at most this share of the bombers.</summary>
    private const int MostStoppedBombers = 80;

    /// <summary>An attacker needs so many warheads for every one that it wants to destroy, and never finds this share of them.</summary>
    private const int WarheadsPerTarget = 2;
    private const int LeastSecondStrike = 10;

    /// <summary>If at least so many warheads would come back, nobody begins a war who has any choice.</summary>
    public const int Deterrent = 3;

    /// <summary>A retaliation is this many times as heavy as the strike, if there are enough warheads left.</summary>
    private const int RetaliationFactor = 2;

    private static int GetBonus(GameState state, int country, ResearchEffectKind kind) => state.Research[country].GetPercent(kind) - 100;

    /// <summary>Power of the warheads in percent of the first ones, or 0 if the country cannot make any.</summary>
    public static int GetYield(GameState state, int country) => Math.Max(0, GetBonus(state, country, ResearchEffectKind.Warheads));

    public static bool HasMissiles(GameState state, int country) => GetBonus(state, country, ResearchEffectKind.Missiles) > 0;

    private static int GetSecondStrike(GameState state, int country) =>
        Math.Clamp(GetBonus(state, country, ResearchEffectKind.SecondStrike), LeastSecondStrike, MostSecondStrike);

    private static int GetInterception(GameState state, int country) =>
        Math.Clamp(GetBonus(state, country, ResearchEffectKind.Interception), 0, MostInterception);

    /// <summary>Whether a country can work on nuclear weapons at all.</summary>
    public static CommandResult CheckProgram(GameState state, CountryId country) =>
        GetYield(state, state.World.IndexOf(country)) == 0 ? CommandResult.NotResearched
        : PeaceRules.IsDisarmed(state, country) ? CommandResult.Disarmed
        : CommandResult.Accepted;

    public static CommandResult Check(GameState state, GameCommand command) => command switch
    {
        SetNuclearProgram { Percent: < 0 or > NuclearForce.MostPercent } => CommandResult.InvalidValue,
        SetNuclearProgram { Percent: 0 } => CommandResult.Accepted,
        SetNuclearProgram set => CheckProgram(state, set.Issuer),
        SetRetaliation => CommandResult.Accepted,
        ScrapWarheads scrap => scrap.Warheads <= 0 ? CommandResult.InvalidValue
            : scrap.Warheads > state.Nuclear.Forces[state.World.IndexOf(scrap.Issuer)].Warheads ? CommandResult.NotEnoughWarheads
            : CommandResult.Accepted,
        LaunchNuclearStrike launch => CheckLaunch(state, launch),
        _ => throw new ArgumentException($"Not about nuclear weapons: {command}.", nameof(command)),
    };

    public static CommandResult Execute(GameState state, GameCommand command, WorldOrder? order)
    {
        var result = Check(state, command);
        if (result != CommandResult.Accepted)
        {
            return result;
        }

        ref var force = ref state.Nuclear.Forces[state.World.IndexOf(command.Issuer)];
        switch (command)
        {
            case SetNuclearProgram set:
                force = force with { Percent = set.Percent };
                break;
            case SetRetaliation set:
                force = force with { Retaliates = set.Retaliates };
                break;
            case ScrapWarheads scrap:
                force = force with { Warheads = force.Warheads - scrap.Warheads };
                break;
            case LaunchNuclearStrike launch:
                Launch(state, launch, order);
                break;
        }

        return result;
    }

    private static CommandResult CheckLaunch(GameState state, LaunchNuclearStrike command)
    {
        if (!state.World.TryGetIndex(command.Target, out var target))
        {
            return CommandResult.UnknownProvince;
        }

        return command.Warheads is <= 0 or > NuclearForce.MostPerStrike ? CommandResult.InvalidValue
            : !state.IsAtWar(command.Issuer, state.World.GetController(target)) ? CommandResult.NotAtWar
            : command.Warheads > state.Nuclear.Forces[state.World.IndexOf(command.Issuer)].Warheads ? CommandResult.NotEnoughWarheads
            : !CanReach(state, command.Issuer, target) ? CommandResult.OutOfReach
            : CommandResult.Accepted;
    }

    /// <summary>Whether missiles or bombers of a country can strike a province.</summary>
    public static bool CanReach(GameState state, CountryId country, int province) =>
        HasMissiles(state, state.World.IndexOf(country)) || state.ArmyOf(country).Any(wing => IsReady(wing) && IsInRange(state, wing, province));

    private static bool IsReady(Division wing) => wing.Type.Symbol == UnitSymbol.Bomber && wing.Path.Count == 0;

    private static bool IsInRange(GameState state, Division wing, int province) =>
        state.Graph.GetDirectDistance(wing.Location, province) <= wing.Type.Range;

    /// <summary>
    /// The day's work for the programme. Ready warheads are cared for in any case. If that takes too much, one of them is given up.
    /// </summary>
    public static void Work(GameState state, int country, Workshop workshop, long work)
    {
        ref var force = ref state.Nuclear.Forces[country];
        if (force.Percent == 0 && force.Warheads == 0)
        {
            return;
        }

        var most = work * NuclearForce.MostPercent / 100;
        var upkeep = force.Warheads * UpkeepPerWarhead;
        if (upkeep > most)
        {
            force = force with { Warheads = force.Warheads - 1 };
        }

        workshop.Spend(Math.Min(upkeep, most));
        if (force.Percent == 0)
        {
            return;
        }

        var (done, needed) = (force.Work + workshop.Spend(work * force.Percent / 100), GetNeeded(force));
        if (done < needed)
        {
            force = force with { Work = done };
            return;
        }

        if (!force.HasPlants)
        {
            force = force with { HasPlants = true, Work = 0 };
            return;
        }

        var made = (int)(done / needed);
        var isNew = !force.IsKnown;
        force = force with { Work = done % needed, Warheads = Math.Min(NuclearForce.MostWarheads, force.Warheads + made), IsKnown = true };
        if (isNew)
        {
            var id = state.World.Countries[country].Id;
            state.Report(new NuclearPowerEmerged(state.Now, id, Array.TrueForAll(state.Nuclear.Forces, other => other.Country == id || !other.IsKnown)));
        }
    }

    private static long GetNeeded(in NuclearForce force) => force.HasPlants ? WarheadWork : PlantWork;

    public static NuclearInfo Describe(GameState state, CountryId country)
    {
        var index = state.World.IndexOf(country);
        var force = state.Nuclear.Forces[index];
        var work = state.Industry[index].Output * EconomySystem.StatePercent(state.Economies[index].Mode) / 100;
        return new(
            force,
            CheckProgram(state, country) == CommandResult.Accepted,
            GetYield(state, index),
            HasMissiles(state, index),
            GetSecondStrike(state, index),
            GetInterception(state, index),
            work * force.Percent / 100,
            force.Warheads * UpkeepPerWarhead,
            GetNeeded(force));
    }

    /// <summary>
    /// The warheads that an attacker has to expect, even if it strikes first. Everyone counts who would help the victim or fights on its side already.
    /// </summary>
    public static DeterrenceInfo GetDeterrence(GameState state, CountryId target, CountryId attacker)
    {
        if (Array.TrueForAll(state.Nuclear.Forces, force => force.Warheads == 0))
        {
            return new(0, []);
        }

        var own = state.World.IndexOf(attacker);
        var threat = state.Nuclear.Forces[own].Warheads;
        var (warheads, protectors) = (0, new List<CountryId>());
        foreach (var country in DiplomacyRules.HelpersOf(state, target, attacker)
            .Concat(state.AlliesOf(target).Where(ally => state.IsAtWar(ally, attacker))).Append(target).Distinct().Order())
        {
            var index = state.World.IndexOf(country);
            var ready = state.Nuclear.Forces[index].Warheads;
            if (ready == 0 || !CanReachCountry(state, country, own))
            {
                continue;
            }

            var left = Math.Max(ready - (threat / WarheadsPerTarget), ready * GetSecondStrike(state, index) / 100);
            var arriving = left * (100 - GetInterception(state, own)) / 100;
            if (arriving > 0)
            {
                warheads += arriving;
                protectors.Add(country);
            }
        }

        return new(warheads, protectors);
    }

    /// <summary>Whether the fear of nuclear weapons keeps a country from attacking another one.</summary>
    public static bool IsDeterred(GameState state, CountryId attacker, CountryId target) =>
        GetDeterrence(state, target, attacker).Warheads >= Deterrent;

    private static bool CanReachCountry(GameState state, CountryId country, int other)
    {
        if (HasMissiles(state, state.World.IndexOf(country)))
        {
            return true;
        }

        Division[] wings = [.. state.ArmyOf(country).Where(IsReady)];
        return wings.Length > 0 && Enumerable.Range(0, state.World.Provinces.Count)
            .Any(province => state.World.GetControllerIndex(province) == other && wings.Any(wing => IsInRange(state, wing, province)));
    }

    /// <summary>
    /// The provinces of an enemy that are worth a strike, the best first: those with the most industry and inhabitants. Occupied provinces of others are spared.
    /// </summary>
    public static IEnumerable<int> FindTargets(GameState state, CountryId country, CountryId enemy) =>
        Enumerable.Range(0, state.World.Provinces.Count)
            .Where(province => state.World.GetController(province) == enemy && state.World.GetOwner(province) == enemy
                && state.Nuclear.Fallout[province] < ProvinceFallout.Full / 2 && CanReach(state, country, province))
            .OrderByDescending(state.World.GetIndustry).ThenByDescending(state.World.GetPopulation).ThenBy(province => province);

    private static void Launch(GameState state, LaunchNuclearStrike command, WorldOrder? order)
    {
        var target = state.World.IndexOf(command.Target);
        var victim = state.World.GetController(target);
        Strike(state, command.Issuer, victim, [(target, command.Warheads)], order, isRetaliation: false);

        // The answer comes at once, before anything else can happen. It is not answered in turn, so this ends.
        var force = state.Nuclear.Forces[state.World.IndexOf(victim)];
        var answer = Math.Min(force.Warheads, command.Warheads * RetaliationFactor);
        if (!force.Retaliates || answer == 0)
        {
            return;
        }

        var targets = ChooseTargets(state, victim, command.Issuer, answer);
        if (targets.Count > 0)
        {
            Strike(state, victim, command.Issuer, targets, order, isRetaliation: true);
        }
    }

    /// <summary>Spreads warheads over an enemy, so that each goes where the most factories are left for it.</summary>
    /// <returns>Provinces with their number of warheads. There are none if no target is within reach.</returns>
    public static IReadOnlyList<(int Province, int Warheads)> ChooseTargets(GameState state, CountryId country, CountryId enemy, int warheads)
    {
        int[] targets = [.. FindTargets(state, country, enemy)];
        var sent = new int[targets.Length];
        for (var i = 0; i < warheads && targets.Length > 0; i++)
        {
            var best = 0;
            for (var other = 1; other < targets.Length; other++)
            {
                best = Worth(other) > Worth(best) ? other : best;
            }

            sent[best]++;
        }

        return [.. targets.Select((province, i) => (province, sent[i])).Where(target => target.Item2 > 0)];

        long Worth(int target) => (1L + state.World.GetIndustry(targets[target])) * Catalog.Unit / (1 + sent[target]);
    }

    private static void Strike(
        GameState state, CountryId by, CountryId against, IReadOnlyList<(int Province, int Warheads)> targets, WorldOrder? order, bool isRetaliation)
    {
        var (own, victim) = (state.World.IndexOf(by), state.World.IndexOf(against));
        var (yield, launched) = (GetYieldInUse(state, own), targets.Sum(target => target.Warheads));
        state.Nuclear.Forces[own] = state.Nuclear.Forces[own] with { Warheads = state.Nuclear.Forces[own].Warheads - launched };
        var (arrived, dead, soot) = (0, 0L, state.Nuclear.Soot);
        foreach (var (province, warheads) in targets)
        {
            var chance = GetChance(state, by, province);
            var hits = 0;
            for (var i = 0; i < warheads; i++)
            {
                hits += state.Events.Draw(100) < chance ? 1 : 0;
            }

            dead += Devastate(state, province, hits, yield);
            arrived += hits;
        }

        var struck = state.Nuclear.Forces[victim];
        var population = Math.Max(1, state.Industry[victim].Population);
        var shock = arrived * ShockPerWarhead * (long)yield / 100 * UsualPopulation / population;

        // Whatever stands on open ground is a target as well.
        var lost = Math.Min((arrived + WarheadsPerTarget - 1) / WarheadsPerTarget, struck.Warheads * (100 - GetSecondStrike(state, victim)) / 100);
        state.Nuclear.Forces[victim] = struck with
        {
            Warheads = struck.Warheads - lost,
            Shock = (int)Math.Min(NuclearForce.MostShock, struck.Shock + shock),
        };
        state.Nuclear.Soot = (int)Math.Min(NuclearSnapshot.FullSoot, soot + ((long)arrived * SootPerWarhead * yield / 100));
        state.Industry.Forget();
        state.ForgetAllSupply();
        state.HasNewConquests = true;
        Remember(state, by, against, order, isRetaliation);
        state.Report(new NuclearStrike(
            state.Now, by, against, [.. targets.Select(target => state.World.Provinces[target.Province].Id).Order()], launched, arrived, dead / Catalog.Unit, isRetaliation));
        if (soot < WinterSoot && state.Nuclear.Soot >= WinterSoot)
        {
            state.Report(new NuclearWinterBegan(state.Now, by));
        }
    }

    /// <summary>Warheads that were made remain, even if the country was not able to make them any more.</summary>
    private static int GetYieldInUse(GameState state, int country) => Math.Max(100, GetYield(state, country));

    /// <summary>The chance in percent that a warhead gets through to a province.</summary>
    public static int GetChance(GameState state, CountryId by, int province)
    {
        var defender = state.World.GetController(province);
        var shield = 100 - GetInterception(state, state.World.IndexOf(defender));
        if (HasMissiles(state, state.World.IndexOf(by)))
        {
            return shield;
        }

        var bombers = state.ArmyOf(by).Count(wing => IsReady(wing) && IsInRange(state, wing, province));
        var fighters = state.Wings.Count(wing => wing.Type.Symbol == UnitSymbol.Fighter && wing.Mission == AirMission.Superiority
            && state.IsAtWar(wing.Owner, by) && wing.Path.Count == 0 && IsInRange(state, wing, province));
        return shield * (100 - (MostStoppedBombers * fighters / Math.Max(1, fighters + bombers))) / 100;
    }

    /// <summary>What some warheads do to a province and everyone in it.</summary>
    /// <returns>The dead inhabitants, in thousandths of a person.</returns>
    private static long Devastate(GameState state, int province, int warheads, int yield)
    {
        var (before, people) = (state.World.GetPopulation(province), state.World.GetPopulation(province));
        var factories = state.World.GetIndustry(province);
        for (var i = 0; i < warheads; i++)
        {
            people -= Math.Min(DeadPerWarhead * yield / 100, people * MostDeadPercent / 100);
            factories -= Math.Min(factories, Math.Max(1, yield / 100));
        }

        if (warheads == 0)
        {
            return 0;
        }

        // Of half a continent, one city is only a small part.
        var force = (long)warheads * yield * Math.Min(before, PeopleInReach) / Math.Max(1, before);
        state.World.SetPopulation(province, people);
        state.SetIndustry(province, factories);
        state.SetDamage(province, (int)Math.Max(state.World.GetDamage(province), Math.Min(MostDamage, state.World.GetDamage(province) + (DamagePerWarhead * force / 100))));
        state.World.SetFortification(province, Math.Max(0, state.World.GetFortification(province) - warheads));
        state.Nuclear.Fallout[province] =
            (int)Math.Min(ProvinceFallout.Full, state.Nuclear.Fallout[province] + (FalloutPerWarhead * force / 100));
        foreach (var division in state.DivisionsIn(province).ToArray())
        {
            for (var i = 0; i < warheads; i++)
            {
                division.Strength = division.Strength * SurvivingTroopsPercent / 100;
                division.Organisation = division.Organisation * SurvivingTroopsPercent / 100;
            }

            if (division.Strength < LowestStrength)
            {
                state.Destroy(division);
            }
        }

        return before - people;
    }

    /// <summary>The victim never forgets it soon. Since the order after the great war, the whole world condemns whoever strikes first.</summary>
    private static void Remember(GameState state, CountryId by, CountryId against, WorldOrder? order, bool isRetaliation)
    {
        state.Memories.Add(new Memory(against, by, MemoryKind.Devastated, state.Now));
        if (isRetaliation || order is null || state.Now < order.From)
        {
            return;
        }

        foreach (var country in state.World.Countries.Select(country => country.Id).Where(country => country != by && country != against && state.IsAlive(country)))
        {
            state.Memories.Add(new Memory(country, by, MemoryKind.Appalled, state.Now));
        }
    }
}
