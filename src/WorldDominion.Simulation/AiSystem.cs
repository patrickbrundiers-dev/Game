using WorldDominion.Contracts;

namespace WorldDominion.Simulation;

/// <summary>
/// Leads all countries except the player's. It sees only the state of the world and acts only through commands,
/// so it has no advantage over a player. Its plans follow from the state and are therefore not saved.
/// </summary>
internal sealed class AiSystem(
    GameState state, EconomySystem economy, AiDiplomacy diplomacy, AiStrategy strategy, AiNavy navy, AiAirForce airForce, IReadOnlyList<WarGoal> goals, WorldOrder? order, AiEmpires empires, AiSupport support, AiNuclear nuclear, AiWishes wishes, CountryId player,
    Func<GameCommand, CommandResult> execute) : ISimulationSystem
{
    private readonly AiEvents _events = new(state, player, execute);
    private readonly AiPolitics _politics = new(state, execute);
    private const int HoursPerDay = 24;

    private readonly AiPeace _peace = new(state, goals, order, player, execute);

    /// <summary>A country thinks about a war once in this many days.</summary>
    private const int WarPlanDays = 90;

    /// <summary>Advantage in percent that a country with aggression 0 would want. Each point of aggression lowers it by one.</summary>
    private const int CautiousAdvantage = 250;

    /// <summary>Advantage in percent over a target of the scenario that is enough for an attack.</summary>
    private const int GoalAdvantage = 80;

    /// <summary>Upkeep may use up this share of the output in peace and in war.</summary>
    private const int PeaceUpkeepPercent = 50;

    /// <summary>In peace a country without plans for conquest is content with this share of its strongest neighbour's power.</summary>
    private const int DefensivePowerPercent = 150;

    /// <summary>Below this share even a peaceful country puts its economy into the service of defence.</summary>
    private const int HopelessPowerPercent = 60;

    private const int WarUpkeepPercent = 80;

    private const int QueueLength = 2;

    /// <summary>Scale for comparing divisions by strength and price.</summary>
    private const long Precision = 1_000_000_000;

    /// <summary>A country arms this long before the first of its aims, or before it looks for victims of its own.</summary>
    private const int ArmingDays = 4 * 365;

    /// <summary>Share of construction while divisions are wanted as well.</summary>
    private const int ConstructionPercent = 20;

    /// <summary>One building project in about this many is for fortifications, if a country needs them.</summary>
    private const int FortificationEvery = 3;

    /// <summary>The computer's countries are content with this level.</summary>
    private const int FortificationLevel = 5;

    /// <summary>A country thinks about its expenses once in this many days and changes them by a small step.</summary>
    private const int SpendingDays = 30;
    private const int SpendingStep = 10;

    /// <summary>In a war the troops come first, so expenses for people and science go down to this.</summary>
    private const int WarSpendingPercent = 20;

    /// <summary>It spends more if the treasury holds its taxes for so many days, and less if they are fewer.</summary>
    private const int RichDays = 365;
    private const int PoorDays = 180;

    /// <summary>With less than the taxes of so many days it borrows.</summary>
    private const int NeedyDays = 30;

    /// <summary>One part in this many of the money that it does not need goes into its debts every month.</summary>
    private const int RepaymentShare = 12;

    /// <summary>Debts in percent of the output of a year: with less it borrows even in peace, with more it saves, and even a war is not worth more.</summary>
    private const int SoundDebtPercent = 60;
    private const int HeavyDebtPercent = 90;
    private const int WarDebtPercent = 110;

    /// <summary>One division in this many is of the strongest type, if the industry can afford it.</summary>
    private const int EliteEvery = 5;
    private const int EliteIndustry = 25;

    /// <summary>Types with this share of the strongest attack belong to the elite.</summary>
    private const int EliteAttackPercent = 70;

    /// <summary>A naval power builds one squadron for this many divisions.</summary>
    private const int SquadronEvery = 6;

    /// <summary>One division in this many guards the coast if enemies can land there.</summary>
    private const int CoastGuardEvery = 12;

    /// <summary>Whoever has this many squadrons is a naval power.</summary>
    private const int LeastSquadrons = 2;

    /// <summary>With fewer transports, nobody begins a war across the sea.</summary>
    private const int LeastTransports = 3;

    /// <summary>A front against an enemy weighs more than a quiet border.</summary>
    private const int WarWeight = 15;

    /// <summary>The front where the country attacks weighs still more.</summary>
    private const int MainTargetWeight = 5 * WarWeight;

    /// <summary>But only if supplies reach it to this share.</summary>
    private const int LeastSupplyForMainTarget = 75;

    /// <summary>A government that is so much less aggressive than that of the start gives up its war goals and looks for no other victims.</summary>
    private const int MilderAggression = 15;

    /// <summary>Helpers of a victim count this much of their power if they have no border with the attacker.</summary>
    private const int DistantHelperPercent = 25;

    public void Tick(GameTime time)
    {
        strategy.Begin();
        _peace.Act();
        _events.Act();
        for (var i = (int)(time.HoursSinceStart % HoursPerDay); i < state.World.Countries.Count; i += HoursPerDay)
        {
            var country = state.World.Countries[i];
            if (country.Id != player)
            {
                if (((time.HoursSinceStart / HoursPerDay) + i) % SpendingDays == 0 && state.Industry[i].Provinces > 0)
                {
                    _politics.Act(country.Id, i);
                    empires.Act(country.Id, i);
                    support.Act(country.Id, i);
                }

                Lead(country, time, i);
            }
        }
    }

    private void Lead(CountryDefinition country, GameTime time, int index)
    {
        diplomacy.Act(country.Id, time, index);
        nuclear.Act(country.Id, index);
        wishes.Act(country.Id, index);
        var army = state.ArmyOf(country.Id);
        var enemies = state.EnemiesOf(country.Id).ToArray();
        var budget = economy.GetBudget(country.Id);
        if (budget.Industry == 0 && army.Count == 0)
        {
            return;
        }

        var theaters = Fronts.FindTheaters(state, country.Id);
        CountryId[] borders = [.. theaters.SelectMany(theater => theater.Neighbours).Distinct().Order()];

        // Later on, countries follow their own strategy instead of the plans of the scenario. So does a government that wants no conquests.
        var aggression = PoliticsRulebook.GetAggression(state, country);
        var wantsConquest = aggression >= country.Ai.Aggression - MilderAggression;
        var ownGoals = strategy.IsActive || !wantsConquest ? [] : goals.Where(goal => goal.Country == country.Id && state.IsAlive(goal.Target)).ToArray();
        var hasPlans = (aggression > 0 && wantsConquest && IsNear(PoliticsRulebook.GetExpansionFrom(state, country), time)) || ownGoals.Any(goal => IsNear(goal.From, time))
            || strategy.WantsArms(country.Id);
        LeadEconomy(country.Id, index, hasPlans || IsWeakerThan(country.Id, borders, HopelessPowerPercent), enemies.Length > 0);
        if (hasPlans || enemies.Length > 0 || IsWeakerThan(country.Id, borders, DefensivePowerPercent))
        {
            Produce(country.Id, index, budget, enemies.Length > 0);
        }

        strategy.Act(country, time, index, borders);
        if (army.Count == 0)
        {
            return;
        }

        // Whoever has aims does not look for other victims until they are reached.
        PursueGoals(country.Id, ownGoals, borders, time);

        // An enemy that cannot be reached over land does not stop further plans.
        if (ownGoals.Length == 0
            && !enemies.Intersect(borders).Any()
            && aggression > 0
            && wantsConquest
            && !strategy.IsTired(country.Id)
            && time >= PoliticsRulebook.GetExpansionFrom(state, country)
            && ((time.HoursSinceStart / HoursPerDay) + index) % WarPlanDays == 0)
        {
            ConsiderWar(country);
        }

        ReleaseIdleGroups(country.Id, army, borders);
        foreach (var theater in theaters)
        {
            var threat = navy.FindThreat(country.Id, theater);
            Deploy(country.Id, theater.Troops, theater.Neighbours, threat == 0 ? 0 : theater.Troops.Count / CoastGuardEvery);
            navy.GuardCoast(country.Id, theater, threat);
        }

        SetOrders(country.Id);
        navy.Act(country.Id, time, index, theaters);
        airForce.Act(country.Id, time, index);
    }

    private static bool IsNear(GameTime plan, GameTime now) => plan.HoursSinceStart - now.HoursSinceStart < ArmingDays * HoursPerDay;

    /// <summary>Chooses the mode of the economy and builds factories where industry is strongest. During a war everything goes to the troops.</summary>
    private void LeadEconomy(CountryId country, int index, bool arms, bool atWar)
    {
        var own = state.Economies[index];
        var mode = atWar ? EconomyMode.War : arms ? EconomyMode.Rearmament : EconomyMode.Peace;
        if (own.Mode != mode)
        {
            execute(new SetEconomyMode(country, mode));
        }

        if (own.ConstructionPercent != ConstructionPercent)
        {
            execute(new SetConstructionShare(country, ConstructionPercent));
        }

        if (((state.Now.HoursSinceStart / HoursPerDay) + index) % SpendingDays == 0)
        {
            LeadSpending(country, index, atWar);
            LeadFinances(country, index, atWar);
        }

        if (atWar || own.Construction.Count > 0)
        {
            return;
        }

        if (state.Now.HoursSinceStart / HoursPerDay % FortificationEvery == 0 && FindBorderToFortify(country) is { } border)
        {
            execute(new BuildFortification(country, state.World.Provinces[border].Id));
            return;
        }

        int? best = null;
        for (var province = 0; province < state.World.Provinces.Count; province++)
        {
            if (state.World.GetIndustry(province) > (best is { } other ? state.World.GetIndustry(other) : 0) && state.CanBuildIn(country, province))
            {
                best = province;
            }
        }

        if (best is { } site)
        {
            execute(new BuildFactory(country, state.World.Provinces[site].Id));
        }
    }

    /// <summary>The weakest fortified border with a neighbour that is aggressive and stronger, and there the province with the most industry.</summary>
    private int? FindBorderToFortify(CountryId country)
    {
        CountryId[] threats = [.. diplomacy.ThreatsOf(country).Where(threat => IsWeakerThan(country, [threat], 100))];
        if (threats.Length == 0)
        {
            return null;
        }

        return Enumerable.Range(0, state.World.Provinces.Count)
            .Where(province => state.CanFortify(country, province) && state.World.GetFortification(province) < FortificationLevel
                && state.Graph.GetNeighbours(province).Any(link => threats.Contains(state.World.GetController(link.Province))))
            .OrderBy(state.World.GetFortification).ThenByDescending(state.World.GetIndustry).ThenBy(province => province)
            .Cast<int?>().FirstOrDefault();
    }

    /// <summary>A full treasury is of no use to anybody. An empty one does not pay any soldiers.</summary>
    private void LeadSpending(CountryId country, int index, bool atWar)
    {
        var own = state.Economies[index];
        var income = state.Industry[index].Output * (100 - EconomySystem.StatePercent(own.Mode)) / 100;
        var step = own.Money > income * RichDays ? SpendingStep : own.Money < income * PoorDays ? -SpendingStep : 0;
        if (atWar && Math.Max(own.Spending.Social, own.Spending.Science) > WarSpendingPercent)
        {
            step = -SpendingStep;
        }

        var (social, science) = (Math.Clamp(own.Spending.Social + step, 0, 100), Math.Clamp(own.Spending.Science + step, 0, 100));
        if (social != own.Spending.Social || science != own.Spending.Science)
        {
            execute(new SetSpending(country, social, science));
        }
    }

    /// <summary>Borrows in need, pays back out of a full treasury and fights crises as long as the debts allow it.</summary>
    private void LeadFinances(CountryId country, int index, bool atWar)
    {
        if (state.Catalog.Finance is null)
        {
            return;
        }

        var own = state.Economies[index];
        var income = EconomySystem.GetIncome(state.Industry[index].Output, own.Mode);
        var debts = FinanceSystem.GetDebtPercent(state, index);
        var borrows = atWar ? debts < WarDebtPercent : debts < SoundDebtPercent && own.Money < income * NeedyDays;
        if (borrows != own.Finances.BorrowsWhenShort)
        {
            execute(new SetAutomaticLoans(country, borrows));
        }

        // The rest is for the people and for science.
        if (!atWar && Math.Min(own.Finances.Debt, (own.Money - (income * RichDays)) / RepaymentShare) is > 0 and var amount)
        {
            execute(new RepayDebt(country, amount));
        }

        if (own.Finances.Crisis == 0)
        {
            return;
        }

        var policy = atWar ? CrisisPolicy.None
            : debts >= HeavyDebtPercent ? CrisisPolicy.Savings
            : debts < SoundDebtPercent && own.Money > income * NeedyDays ? CrisisPolicy.Stimulus
            : CrisisPolicy.None;
        if (policy != own.Finances.Policy)
        {
            execute(new SetCrisisPolicy(country, policy));
        }
    }

    private void Produce(CountryId country, int index, (int Industry, long Output, long Upkeep) budget, bool atWar)
    {
        var own = state.Economies[index];
        if (own.LacksFuel)
        {
            // Without fuel nobody can build or use such equipment, and everything behind it in the queue would wait.
            for (var i = own.Queue.Count - 1; i >= 0; i--)
            {
                if (state.Catalog.UnitTypes[own.Queue[i].Type].DailyNeeds.Count > 0)
                {
                    execute(new CancelProduction(country, i));
                }
            }
        }

        var limit = budget.Output * (atWar ? WarUpkeepPercent : PeaceUpkeepPercent) / 100;
        if (own.Queue.Count >= QueueLength || budget.Upkeep >= limit)
        {
            return;
        }

        if (!PeaceRules.AllowsMore(state, country))
        {
            return;
        }

        // Whatever has a successor that the country can raise is out of date.
        var types = state.Catalog.UnitTypes.Values
            .Where(type => state.CanRaise(country, type) && PeaceRules.Allows(state, country, type)
                && !(own.LacksFuel && type.DailyNeeds.Count > 0)
                && !(type.Successor is { } next && state.CanRaise(country, state.Catalog.UnitTypes[next])))
            .OrderBy(CostOf).ThenBy(type => type.Id).ToArray();
        var troops = types.Where(type => type.IsLand).ToArray();
        var number = own.FormedDivisions + own.Queue.Count + 1;
        var elite = budget.Industry >= EliteIndustry && number % EliteEvery == 0 && !own.LacksFuel;

        // The usual division is the one that holds best for its price.
        var type = elite
            ? ChooseElite(troops, number / EliteEvery)
            : troops.MaxBy(type => type.Defense * type.Protection * Precision / CostOf(type));
        if (number % SquadronEvery == 0
            && state.FleetOf(country).Count() >= LeastSquadrons
            && state.FindShipyard(country) is not null
            && types.FirstOrDefault(type => type.IsNaval) is { } ship)
        {
            type = ship;
        }
        else if (airForce.ChooseWing(country, budget.Industry, types) is { } wing)
        {
            type = wing;
        }

        if (type is not null)
        {
            execute(new ProduceDivision(country, type.Id));
        }

        long CostOf(UnitTypeDefinition type) => state.Catalog.FullWorkOf(state.Catalog.DivisionOf(type.Id));
    }

    /// <summary>Takes turns between the types that attack almost as well as the best one.</summary>
    private static UnitTypeDefinition? ChooseElite(UnitTypeDefinition[] types, int turn)
    {
        var best = types.Select(type => type.Attack).DefaultIfEmpty().Max();
        var elite = types.Where(type => type.Attack * 100 >= best * EliteAttackPercent).ToArray();
        return elite.Length == 0 ? null : elite[turn % elite.Length];
    }

    /// <summary>Whether a country has less than this share of its strongest neighbour's power.</summary>
    private bool IsWeakerThan(CountryId country, CountryId[] borders, int percent) =>
        borders.Length > 0 && state.PowerOf(country) * 100 < borders.Max(state.PowerOf) * percent;

    /// <summary>Attacks the targets of the scenario when their time has come. Who might help them does not deter it.</summary>
    private void PursueGoals(CountryId country, WarGoal[] ownGoals, CountryId[] borders, GameTime time)
    {
        foreach (var goal in ownGoals)
        {
            if (time >= goal.From
                && !state.IsAtWar(country, goal.Target)
                && !state.Relations.IsBound(country, goal.Target)
                && state.PowerOf(country) * 100 >= state.PowerOf(goal.Target) * GoalAdvantage
                && !NuclearRules.IsDeterred(state, country, goal.Target)
                && (borders.Contains(goal.Target)
                    || (state.TransportsOf(country) >= LeastTransports && Fronts.CanLand(state, country, goal.Target))))
            {
                execute(new DeclareWar(country, goal.Target));
            }
        }
    }

    /// <summary>Attacks the richest neighbour that is weak enough. Neighbours of overseas provinces do not count.</summary>
    private void ConsiderWar(CountryDefinition country)
    {
        var victim = Fronts.FindNeighboursOfMainland(state, country)
            .Where(other => DiplomacyRules.CheckWar(state, country.Id, other) == CommandResult.Accepted)
            .Where(other => !strategy.HasFoughtRecently(country.Id, other))
            .Where(other => SideAgainst(country.Id, other) * 100
                >= SideOf(other, country.Id) * (CautiousAdvantage - PoliticsRulebook.GetAggression(state, country)))
            .Where(other => !NuclearRules.IsDeterred(state, country.Id, other))
            .Select(other => (Country: other, economy.GetBudget(other).Industry))
            .OrderByDescending(other => other.Industry).ThenBy(other => other.Country)
            .Select(other => (CountryId?)other.Country)
            .FirstOrDefault();
        if (victim is { } target)
        {
            execute(new DeclareWar(country.Id, target));
        }
    }

    /// <summary>The power of a country and of its allies that fight the target already.</summary>
    private long SideAgainst(CountryId country, CountryId target) => state.PowerOf(country)
        + state.AlliesOf(country).Where(ally => state.IsAtWar(ally, target)).Sum(state.PowerOf);

    /// <summary>The power of a victim and of everyone who would help it.</summary>
    private long SideOf(CountryId victim, CountryId attacker)
    {
        var borders = state.FindNeighbours(attacker, _ => true);
        return state.PowerOf(victim) + DiplomacyRules.HelpersOf(state, victim, attacker)
            .Sum(helper => state.PowerOf(helper) * (borders.Contains(helper) ? 100 : DistantHelperPercent) / 100);
    }

    private bool NeedsTroops(CountryId country, CountryId neighbour) =>
        state.TroopsOf(neighbour).Any() || state.IsAtWar(country, neighbour);

    private void ReleaseIdleGroups(CountryId country, IReadOnlyList<Division> army, CountryId[] borders)
    {
        // Hardly any group is idle, so nothing is copied as long as there is none.
        List<ArmyGroup>? idle = null;
        foreach (var group in state.ArmyGroups.Values)
        {
            if (group.Owner == country && (group.Target is not { } target || !borders.Contains(target) || !NeedsTroops(country, target)))
            {
                (idle ??= []).Add(group);
            }
        }

        foreach (var group in idle ?? [])
        {
            execute(new AssignToArmyGroup(
                country, null, [.. army.Where(division => division.ArmyGroup == group.Id).Select(division => division.Id)]));
        }
    }

    /// <summary>Keeps one army group on every border of a theater that needs troops, and some divisions free for the coast.</summary>
    private void Deploy(CountryId country, IReadOnlyList<Division> army, CountryId[] borders, int guards)
    {
        var fronts = borders.Where(other => NeedsTroops(country, other)).ToArray();
        var groups = state.ArmyGroups.Values.Where(group => group.Owner == country).ToList();
        if (fronts.Length == 0)
        {
            return;
        }

        CountryId? goal = FindMainTarget(country, fronts) is { } target && CanSupplyFrontTo(country, target) ? target : null;
        var wanted = ArmyGroupSystem.Share(army.Count - guards, [.. fronts.Select(other =>
            (state.TroopsOf(other).Count() + 2) * (other == goal ? MainTargetWeight : state.IsAtWar(country, other) ? WarWeight : 1))]);
        var members = army.ToLookup(division => division.ArmyGroup);
        var free = members[null].ToList();
        var missing = new List<(CountryId Front, int Count)>();
        List<Division>[] present = [.. fronts.Select(front =>
            groups.Find(group => group.Target == front) is { } group ? members[group.Id].ToList() : [])];
        var needsHelp = fronts.Where((front, i) => present[i].Count < wanted[i] && state.IsAtWar(country, front)).Any();
        for (var i = 0; i < fronts.Length; i++)
        {
            // Only clear surpluses are moved, otherwise the divisions would travel between the fronts all the time.
            // A war cannot wait, so then a quiet border gives away all it does not need.
            var (there, surplus) = (present[i], present[i].Count - wanted[i]);
            if (surplus > (needsHelp && !state.IsAtWar(country, fronts[i]) ? 0 : Math.Max(1, wanted[i] / 4)))
            {
                free.AddRange(there.Where(division => !division.IsFighting && !division.IsRetreating).Take(surplus));
            }
            else if (surplus < 0)
            {
                missing.Add((fronts[i], -surplus));
            }
        }

        foreach (var (front, count) in missing.OrderByDescending(front => front.Count).ThenBy(front => front.Front))
        {
            var chosen = free.Take(count).ToArray();
            free.RemoveRange(0, chosen.Length);
            if (chosen.Length > 0)
            {
                Send(country, chosen, front);
            }
        }
    }

    /// <summary>
    /// Attacks the weakest enemy first, if the country is not weaker itself. On all other fronts an army group holds,
    /// because defenders have the advantage, until it is as strong as all troops of the enemy.
    /// </summary>
    private void SetOrders(CountryId country)
    {
        var groups = state.ArmyGroups.Values.Where(group => group.Owner == country).ToArray();
        var goal = FindMainTarget(country, groups.Select(group => group.Target).OfType<CountryId>());
        foreach (var group in groups)
        {
            if (group.Target is { } target)
            {
                var attacks = state.IsAtWar(country, target)
                    && (target == goal
                        || state.TroopsOf(country).Where(division => division.ArmyGroup == group.Id).Sum(division => (long)division.Power)
                            >= state.PowerOf(target));
                var order = attacks ? ArmyGroupOrder.Attack : ArmyGroupOrder.Hold;
                if (group.Order != order)
                {
                    execute(new SetArmyGroupOrder(country, group.Id, order, target));
                }
            }
        }
    }

    /// <summary>The weakest enemy, unless the country is weaker itself. One enemy after the other is beaten with superior forces.</summary>
    private CountryId? FindMainTarget(CountryId country, IEnumerable<CountryId> neighbours) =>
        neighbours.Where(target => state.IsAtWar(country, target) && state.PowerOf(country) >= state.PowerOf(target))
            .OrderBy(state.PowerOf).ThenBy(target => target).Select(target => (CountryId?)target).FirstOrDefault();

    /// <summary>Whether a large army at the border with an enemy would get what it needs. Otherwise it starves far away, while others attack at home.</summary>
    private bool CanSupplyFrontTo(CountryId country, CountryId target)
    {
        for (var province = 0; province < state.World.Provinces.Count; province++)
        {
            if (state.World.GetController(province) == country
                && state.GetSupplyIn(country, province) >= LeastSupplyForMainTarget
                && state.Graph.GetNeighbours(province).Any(link => state.World.GetController(link.Province) == target))
            {
                return true;
            }
        }

        return false;
    }

    private void Send(CountryId country, Division[] divisions, CountryId front)
    {
        DivisionId[] ids = [.. divisions.Select(division => division.Id)];
        var group = state.ArmyGroups.Values.FirstOrDefault(group => group.Owner == country && group.Target == front);
        if (group is not null)
        {
            execute(new AssignToArmyGroup(country, group.Id, ids));
            return;
        }

        var id = state.NextArmyGroup;
        execute(new CreateArmyGroup(country, ids));
        execute(new SetArmyGroupOrder(country, id, ArmyGroupOrder.Hold, front));
    }
}
