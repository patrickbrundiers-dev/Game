using System.Globalization;
using System.Security.Cryptography;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging;
using WorldDominion.Application;
using WorldDominion.Contracts;
using WorldDominion.Infrastructure.Scenarios;
using static WorldDominion.Infrastructure.Persistence.SqliteConnections;

namespace WorldDominion.Infrastructure.Persistence;

/// <summary>Keeps the scenario in an SQLite file that <see cref="SqliteDatabaseInitializer"/> has prepared.</summary>
public sealed partial class SqliteWorldDataStore(string databasePath, ILogger<SqliteWorldDataStore> logger) : IWorldDataStore
{
    private const string ChecksumKey = "scenario.checksum";
    private const string IdKey = "scenario.id";
    private const string NameKey = "scenario.name";
    private const string StartHourKey = "scenario.start_hour";
    private const string FactoryCostKey = "scenario.factory_cost";

    // Purposes of rows in good_amount.
    private const string Input = "Input";
    private const string Deposit = "Deposit";
    private const string Equipment = "Equipment";
    private const string DailyNeed = "DailyNeed";
    private const string Factory = "Factory";
    private const string Fortification = "Fortification";

    /// <inheritdoc />
    /// <exception cref="WorldDataException">The scenario file is damaged or contradicts itself.</exception>
    public bool ImportIfChanged(Stream scenario, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(scenario);
        using var buffer = new MemoryStream();
        scenario.CopyTo(buffer);
        var checksum = Convert.ToHexStringLower(SHA256.HashData(buffer.GetBuffer().AsSpan(0, (int)buffer.Length)));

        using var connection = Open(databasePath);
        if (ReadMetadata(connection, ChecksumKey) == checksum)
        {
            return false;
        }

        buffer.Position = 0;
        var world = WorldDataFile.Read(buffer);
        cancellationToken.ThrowIfCancellationRequested();

        using var transaction = connection.BeginTransaction();
        foreach (var table in new[] { "colony_province", "colony", "dependency_start", "politics_start_party", "politics_start", "party_trend", "party_effect", "party", "politics_rules", "finance_start", "finance_rules", "event_effect", "event_choice", "event_condition", "world_event", "event_rules", "world_order", "river", "weather", "land", "technology_origin", "technology_effect", "technology_requirement", "technology", "country_strength", "strait_guard", "sea_coast", "sea_link", "sea_zone", "good_amount", "good", "war_goal", "treaty_plan", "division_start", "unit_type", "lake", "province_geometry", "province_ownership", "province", "country", "terrain", "population_growth", "population_region" })
        {
            Execute(connection, transaction, $"DELETE FROM {table};", Array.Empty<object>());
        }

        InsertAll(connection, transaction, world, cancellationToken);
        WriteMetadata(connection, transaction, IdKey, world.ScenarioId);
        WriteMetadata(connection, transaction, NameKey, world.Name);
        WriteMetadata(connection, transaction, StartHourKey, world.StartTime.HoursSinceStart.ToString(CultureInfo.InvariantCulture));
        WriteMetadata(connection, transaction, FactoryCostKey, world.Factory.Cost.ToString(CultureInfo.InvariantCulture));
        WriteMetadata(connection, transaction, ChecksumKey, checksum);
        transaction.Commit();
        LogImported(world.ScenarioId, world.Countries.Count, world.Provinces.Count);
        return true;
    }

    /// <inheritdoc />
    public WorldData Load()
    {
        using var connection = Open(databasePath);
        var id = ReadMetadata(connection, IdKey)
            ?? throw new InvalidOperationException("No scenario has been imported yet.");
        var amounts = Query(
                connection,
                "SELECT purpose, owner_id, good_id, amount FROM good_amount ORDER BY purpose, owner_id, good_id;",
                row => (Key: (row.GetString(0), row.GetString(1)), Amount: new GoodAmount(new(row.GetString(2)), row.GetInt32(3))))
            .ToLookup(row => row.Key, row => row.Amount);
        GoodAmount[] Amounts(string purpose, string owner) => [.. amounts[(purpose, owner)]];
        var links = Query(
                connection,
                "SELECT from_id, to_id FROM sea_link ORDER BY from_id, to_id;",
                row => (Zone: row.GetString(0), Link: new SeaZoneId(row.GetString(1))))
            .ToLookup(row => row.Zone, row => row.Link);
        var coasts = Query(
                connection,
                "SELECT zone_id, province_id FROM sea_coast ORDER BY zone_id, province_id;",
                row => (Zone: row.GetString(0), Coast: new ProvinceId(row.GetString(1))))
            .ToLookup(row => row.Zone, row => row.Coast);
        var strengths = Query(
                connection,
                "SELECT country_id, branch FROM country_strength ORDER BY country_id, position;",
                row => (Country: row.GetString(0), Branch: Enum.Parse<ResearchBranch>(row.GetString(1))))
            .ToLookup(row => row.Country, row => row.Branch);
        var requirements = Query(
                connection,
                "SELECT technology_id, required_id FROM technology_requirement ORDER BY technology_id, position;",
                row => (Technology: row.GetString(0), Required: new TechnologyId(row.GetString(1))))
            .ToLookup(row => row.Technology, row => row.Required);
        var effects = Query(
                connection,
                "SELECT technology_id, kind, units, percent FROM technology_effect ORDER BY technology_id, position;",
                row => (Technology: row.GetString(0), Effect: new ResearchEffect(
                    Enum.Parse<ResearchEffectKind>(row.GetString(1)),
                    row.IsDBNull(2) ? null : Enum.Parse<UnitClass>(row.GetString(2)),
                    row.GetInt32(3))))
            .ToLookup(row => row.Technology, row => row.Effect);
        var origins = Query(
                connection,
                "SELECT technology_id, country_id, year FROM technology_origin ORDER BY technology_id, position;",
                row => (Technology: row.GetString(0), Origin: new TechnologyOrigin(new(row.GetString(1)), row.GetInt32(2))))
            .ToLookup(row => row.Technology, row => row.Origin);
        var growth = Query(
                connection,
                "SELECT region_id, year, rate FROM population_growth ORDER BY region_id, year;",
                row => (Region: row.GetString(0), Growth: new GrowthRate(row.GetInt32(1), row.GetInt32(2))))
            .ToLookup(row => row.Region, row => row.Growth);
        return new WorldData(
            id,
            ReadMetadata(connection, NameKey)!,
            new GameTime(long.Parse(ReadMetadata(connection, StartHourKey)!, CultureInfo.InvariantCulture)),
            Query(
                connection,
                """
                SELECT id, name, official_name, government, capital_name, capital_longitude, capital_latitude, color_rgb, playable,
                    capital_province_id, ai_aggression, ai_expansion_from_hour, economy, known_until, name_form
                FROM country ORDER BY id;
                """,
                row => new CountryDefinition(
                    new(row.GetString(0)),
                    row.GetString(1),
                    row.GetString(2),
                    row.GetString(3),
                    new CapitalDefinition(row.GetString(4), row.GetDouble(5), row.GetDouble(6)),
                    row.GetInt32(7),
                    row.GetBoolean(8),
                    new(row.GetString(9)),
                    new AiProfile(row.GetInt32(10), new GameTime(row.GetInt64(11))),
                    new ResearchProfile(row.GetInt32(13), [.. strengths[row.GetString(0)]]),
                    Enum.Parse<EconomyMode>(row.GetString(12)),
                    Enum.Parse<NameForm>(row.GetString(14)))),
            Query(
                connection,
                "SELECT id, name, area_km2, industry, population, region_id, terrain_id, climate, fortification, formerly FROM province ORDER BY id;",
                row => new ProvinceDefinition(
                    new(row.GetString(0)),
                    row.GetString(1),
                    row.GetInt32(2),
                    row.GetInt32(3),
                    row.GetInt32(4),
                    Amounts(Deposit, row.GetString(0)),
                    row.IsDBNull(5) ? null : new PopulationRegionId(row.GetString(5)),
                    row.IsDBNull(6) ? null : new TerrainId(row.GetString(6)),
                    row.GetString(7),
                    row.GetInt32(8),
                    row.IsDBNull(9) ? null : new ProvinceId(row.GetString(9)))),
            Query(
                connection,
                "SELECT province_id, country_id, valid_from_hour FROM province_ownership ORDER BY province_id, valid_from_hour;",
                row => new ProvinceOwnership(new(row.GetString(0)), new(row.GetString(1)), new GameTime(row.GetInt64(2)))),
            Query(
                connection,
                "SELECT province_id, polygons FROM province_geometry ORDER BY province_id;",
                row => new ProvinceGeometry(new(row.GetString(0)), PolygonBlob.Read(row.GetFieldValue<byte[]>(1)))),
            [.. Query(connection, "SELECT polygons FROM lake ORDER BY id;", row => PolygonBlob.Read(row.GetFieldValue<byte[]>(0)))
                .SelectMany(polygons => polygons)],
            Query(
                connection,
                "SELECT id, name, centre_longitude, centre_latitude, polygons FROM sea_zone ORDER BY position;",
                row => new SeaZoneDefinition(
                    new(row.GetString(0)),
                    row.GetString(1),
                    new GeoPoint(row.GetInt32(2), row.GetInt32(3)),
                    PolygonBlob.Read(row.GetFieldValue<byte[]>(4)),
                    [.. links[row.GetString(0)]],
                    [.. coasts[row.GetString(0)]])),
            [.. Query(
                    connection,
                    "SELECT first_id, second_id, province_id FROM strait_guard ORDER BY first_id, second_id, province_id;",
                    row => (First: row.GetString(0), Second: row.GetString(1), Guard: new ProvinceId(row.GetString(2))))
                .GroupBy(row => (row.First, row.Second), row => row.Guard)
                .Select(strait => new StraitDefinition(new(strait.Key.First), new(strait.Key.Second), [.. strait]))],
            new FactoryDefinition(
                int.Parse(ReadMetadata(connection, FactoryCostKey)!, CultureInfo.InvariantCulture), Amounts(Factory, string.Empty)),
            Query(
                connection,
                "SELECT id, name, price, work FROM good ORDER BY position;",
                row => new GoodDefinition(
                    new(row.GetString(0)), row.GetString(1), row.GetInt32(2), row.GetInt32(3), Amounts(Input, row.GetString(0)))),
            Query(
                connection,
                """
                SELECT id, name, symbol, km_per_day, attack, defense, cost, division_name, division_short_name, soldiers,
                    protection, technology_id, successor_id, range_km
                FROM unit_type ORDER BY id;
                """,
                row => new UnitTypeDefinition(
                    new(row.GetString(0)),
                    row.GetString(1),
                    Enum.Parse<UnitSymbol>(row.GetString(2)),
                    row.GetInt32(3),
                    row.GetInt32(4),
                    row.GetInt32(5),
                    row.GetInt32(6),
                    row.GetString(7),
                    row.GetString(8),
                    row.GetInt32(9),
                    Amounts(Equipment, row.GetString(0)),
                    Amounts(DailyNeed, row.GetString(0)),
                    row.GetInt32(10),
                    row.IsDBNull(11) ? null : new TechnologyId(row.GetString(11)),
                    row.IsDBNull(12) ? null : new UnitTypeId(row.GetString(12)),
                    row.GetInt32(13))),
            Query(
                connection,
                "SELECT id, name, short_name, unit_type_id, country_id, place_id FROM division_start ORDER BY id;",
                row => new DivisionDefinition(
                    new(row.GetInt32(0)),
                    row.GetString(1),
                    row.GetString(2),
                    new(row.GetString(3)),
                    new(row.GetString(4)),
                    new(row.GetString(5)))),
            Query(
                connection,
                "SELECT kind, first_id, second_id, from_hour, until_hour FROM treaty_plan ORDER BY position;",
                row => new TreatyDefinition(
                    Enum.Parse<TreatyKind>(row.GetString(0)),
                    new(row.GetString(1)),
                    new(row.GetString(2)),
                    new GameTime(row.GetInt64(3)),
                    row.IsDBNull(4) ? null : new GameTime(row.GetInt64(4)))),
            Query(
                connection,
                "SELECT country_id, target_id, from_hour FROM war_goal ORDER BY position;",
                row => new WarGoal(new(row.GetString(0)), new(row.GetString(1)), new GameTime(row.GetInt64(2)))),
            Query(
                connection,
                "SELECT id, name, text, branch, year, cost, is_national FROM technology ORDER BY position;",
                row => new TechnologyDefinition(
                    new(row.GetString(0)),
                    row.GetString(1),
                    row.GetString(2),
                    Enum.Parse<ResearchBranch>(row.GetString(3)),
                    row.GetInt32(4),
                    row.GetInt32(5),
                    [.. requirements[row.GetString(0)]],
                    [.. effects[row.GetString(0)]],
                    [.. origins[row.GetString(0)]],
                    row.GetBoolean(6))),
            Query(
                connection,
                "SELECT id, name FROM population_region ORDER BY id;",
                row => new PopulationRegion(new(row.GetString(0)), row.GetString(1), [.. growth[row.GetString(0)]])),
            Query(
                connection,
                "SELECT from_hour, great_powers FROM world_order;",
                row => new WorldOrder(new GameTime(row.GetInt64(0)), row.GetInt32(1))).SingleOrDefault(),
            Query(
                connection,
                "SELECT river_penalty, fortification_levels, fortification_penalty, fortification_cost FROM land;",
                row => new LandDefinition(
                    Query(
                        connection,
                        "SELECT id, name, attack_penalty, vehicle_penalty, march_percent FROM terrain ORDER BY id;",
                        entry => new TerrainDefinition(new(entry.GetString(0)), entry.GetString(1), entry.GetInt32(2), entry.GetInt32(3), entry.GetInt32(4))),
                    [.. Query(
                        connection,
                        "SELECT ground, name, attack_penalty, march_percent, recovery_percent FROM weather;",
                        entry => new WeatherDefinition(
                            Enum.Parse<GroundCondition>(entry.GetString(0)), entry.GetString(1), entry.GetInt32(2), entry.GetInt32(3), entry.GetInt32(4)))
                        .OrderBy(weather => weather.Ground)],
                    Query(
                        connection,
                        "SELECT first_id, second_id FROM river ORDER BY first_id, second_id;",
                        entry => new RiverDefinition(new(entry.GetString(0)), new(entry.GetString(1)))),
                    row.GetInt32(0),
                    new FortificationDefinition(row.GetInt32(1), row.GetInt32(2), row.GetInt32(3), Amounts(Fortification, string.Empty))))
                .SingleOrDefault(),
            Query(
                connection,
                "SELECT daily_chance, decision_days FROM event_rules;",
                row => new EventRules(row.GetInt32(0), row.GetInt32(1), LoadEvents(connection))).SingleOrDefault(),
            Query(
                connection,
                """
                SELECT base_interest, debt_interest, crisis_interest, credit_percent, bankruptcy_percent, crisis_loss, crisis_chance
                FROM finance_rules;
                """,
                row => new FinanceRules(
                    row.GetInt32(0), row.GetInt32(1), row.GetInt32(2), row.GetInt32(3), row.GetInt32(4), row.GetInt32(5), row.GetInt32(6),
                    Query(
                        connection,
                        "SELECT country_id, debt_percent, crisis FROM finance_start ORDER BY country_id;",
                        entry => new FinanceStart(new(entry.GetString(0)), entry.GetInt32(1), entry.GetInt32(2))))).SingleOrDefault(),
            Query(
                connection,
                "SELECT election_months, most_loss, unrest_limit, democracy_limit FROM politics_rules;",
                row => new PoliticsRules(
                    row.GetInt32(0), row.GetInt32(1), row.GetInt32(2), row.GetInt32(3), LoadParties(connection), LoadPoliticsStarts(connection)))
                .SingleOrDefault(),
            LoadColonies(connection) is { Count: > 0 } colonies ? colonies : null,
            Query(
                connection,
                "SELECT subject_id, overlord_id, autonomy FROM dependency_start ORDER BY subject_id;",
                row => new DependencyDefinition(new(row.GetString(0)), new(row.GetString(1)), row.GetInt32(2)))
                is { Count: > 0 } dependencies ? dependencies : null);
    }

    private static List<ColonyDefinition> LoadColonies(SqliteConnection connection)
    {
        var provinces = Query(
                connection,
                "SELECT country_id, province_id FROM colony_province ORDER BY country_id, province_id;",
                row => (Country: row.GetString(0), Province: new ProvinceId(row.GetString(1))))
            .ToLookup(row => row.Country, row => row.Province);
        return Query(
            connection,
            "SELECT country_id, from_hour, until_hour FROM colony ORDER BY country_id;",
            row => new ColonyDefinition(
                new(row.GetString(0)), new GameTime(row.GetInt64(1)), new GameTime(row.GetInt64(2)), [.. provinces[row.GetString(0)]]));
    }

    private static List<PartyDefinition> LoadParties(SqliteConnection connection)
    {
        var effects = Query(
                connection,
                "SELECT party_id, kind, percent FROM party_effect ORDER BY party_id, position;",
                row => (Party: row.GetString(0), Effect: new PartyEffect(Enum.Parse<ResearchEffectKind>(row.GetString(1)), row.GetInt32(2))))
            .ToLookup(row => row.Party, row => row.Effect);
        var trends = Query(
                connection,
                "SELECT party_id, year, percent FROM party_trend ORDER BY party_id, year;",
                row => (Party: row.GetString(0), Trend: new PartyTrend(row.GetInt32(1), row.GetInt32(2))))
            .ToLookup(row => row.Party, row => row.Trend);
        return Query(
            connection,
            "SELECT id, name, color_rgb, form, is_radical, aggression, usual_support FROM party ORDER BY id;",
            row => new PartyDefinition(
                new(row.GetString(0)),
                row.GetString(1),
                row.GetInt32(2),
                Enum.Parse<GovernmentForm>(row.GetString(3)),
                row.GetBoolean(4),
                row.GetInt32(5),
                row.GetInt32(6),
                [.. effects[row.GetString(0)]],
                [.. trends[row.GetString(0)]]));
    }

    private static List<PoliticsStart> LoadPoliticsStarts(SqliteConnection connection)
    {
        var parties = Query(
                connection,
                "SELECT country_id, party_id, support, name FROM politics_start_party ORDER BY country_id, party_id;",
                row => (
                    Country: row.GetString(0),
                    Party: new PartyId(row.GetString(1)),
                    Support: row.IsDBNull(2) ? (int?)null : row.GetInt32(2),
                    Name: row.IsDBNull(3) ? null : row.GetString(3)))
            .ToLookup(row => row.Country);
        return Query(
            connection,
            "SELECT country_id, form, ruling_id, satisfaction, election_months, next_election_hour FROM politics_start ORDER BY country_id;",
            row => new PoliticsStart(
                new(row.GetString(0)),
                Enum.Parse<GovernmentForm>(row.GetString(1)),
                new(row.GetString(2)),
                row.GetInt32(3),
                row.GetInt32(4),
                row.IsDBNull(5) ? null : new GameTime(row.GetInt64(5)),
                [.. parties[row.GetString(0)].Where(entry => entry.Support is not null).Select(entry => new PartySupport(entry.Party, entry.Support!.Value))],
                [.. parties[row.GetString(0)].Where(entry => entry.Name is not null).Select(entry => new PartyName(entry.Party, entry.Name!))]));
    }

    private static void InsertPolitics(SqliteConnection connection, SqliteTransaction transaction, PoliticsRules rules)
    {
        Execute(
            connection,
            transaction,
            "INSERT INTO politics_rules (id, election_months, most_loss, unrest_limit, democracy_limit) VALUES (1, $0, $1, $2, $3);",
            [rules.ElectionMonths, rules.MostLoss, rules.UnrestLimit, rules.DemocracyLimit]);
        Execute(
            connection,
            transaction,
            "INSERT INTO party (id, name, color_rgb, form, is_radical, aggression, usual_support) VALUES ($0, $1, $2, $3, $4, $5, $6);",
            rules.Parties.Select(party => new object[]
            {
                party.Id.Value, party.Name, party.ColorRgb, party.Form.ToString(), party.IsRadical ? 1 : 0, party.Aggression, party.UsualSupport,
            }));
        Execute(
            connection,
            transaction,
            "INSERT INTO party_effect (party_id, position, kind, percent) VALUES ($0, $1, $2, $3);",
            rules.Parties.SelectMany(party => party.Effects.Select(
                (effect, i) => new object[] { party.Id.Value, i, effect.Kind.ToString(), effect.Percent })));
        Execute(
            connection,
            transaction,
            "INSERT INTO party_trend (party_id, year, percent) VALUES ($0, $1, $2);",
            rules.Parties.SelectMany(party => party.Trend.Select(trend => new object[] { party.Id.Value, trend.Year, trend.Percent })));
        Execute(
            connection,
            transaction,
            """
            INSERT INTO politics_start (country_id, form, ruling_id, satisfaction, election_months, next_election_hour)
            VALUES ($0, $1, $2, $3, $4, $5);
            """,
            rules.Starts.Select(start => new object[]
            {
                start.Country.Value, start.Form.ToString(), start.Ruling.Value, start.Satisfaction, start.ElectionMonths,
                start.NextElection is { } next ? next.HoursSinceStart : DBNull.Value,
            }));
        Execute(
            connection,
            transaction,
            "INSERT INTO politics_start_party (country_id, party_id, support, name) VALUES ($0, $1, $2, $3);",
            rules.Starts.SelectMany(start => rules.Parties
                .Select(party => (
                    party.Id,
                    Support: start.Support.Where(entry => entry.Party == party.Id).Select(entry => (int?)entry.Permille).FirstOrDefault(),
                    Name: start.Names.Where(entry => entry.Party == party.Id).Select(entry => entry.Name).FirstOrDefault()))
                .Where(entry => entry.Support is not null || entry.Name is not null)
                .Select(entry => new object[]
                {
                    start.Country.Value, entry.Id.Value, entry.Support is { } support ? support : DBNull.Value, entry.Name ?? (object)DBNull.Value,
                })));
    }

    private static List<WorldEventDefinition> LoadEvents(SqliteConnection connection)
    {
        var conditions = Query(
                connection,
                "SELECT event_id, kind, value, technology_id FROM event_condition ORDER BY event_id, position;",
                row => (Event: row.GetString(0), Condition: new EventCondition(
                    Enum.Parse<EventConditionKind>(row.GetString(1)), row.GetInt32(2), row.IsDBNull(3) ? null : new TechnologyId(row.GetString(3)))))
            .ToLookup(row => row.Event, row => row.Condition);
        var effects = Query(
                connection,
                "SELECT event_id, choice, kind, amount, days, improves, next_id, country_id, party_id, form FROM event_effect ORDER BY event_id, choice, position;",
                row => (Key: (row.GetString(0), row.GetInt32(1)), Effect: new EventEffect(
                    Enum.Parse<EventEffectKind>(row.GetString(2)),
                    row.GetInt32(3),
                    row.GetInt32(4),
                    row.IsDBNull(5) ? null : Enum.Parse<ResearchEffectKind>(row.GetString(5)),
                    row.IsDBNull(6) ? null : new WorldEventId(row.GetString(6)),
                    row.IsDBNull(7) ? null : new CountryId(row.GetString(7)),
                    row.IsDBNull(8) ? null : new PartyId(row.GetString(8)),
                    row.IsDBNull(9) ? null : Enum.Parse<GovernmentForm>(row.GetString(9)))))
            .ToLookup(row => row.Key, row => row.Effect);
        var choices = Query(
                connection,
                "SELECT event_id, position, label, news, weight FROM event_choice ORDER BY event_id, position;",
                row => (Event: row.GetString(0), Choice: new EventChoice(
                    row.GetString(2), row.GetString(3), row.GetInt32(4), [.. effects[(row.GetString(0), row.GetInt32(1))]])))
            .ToLookup(row => row.Event, row => row.Choice);
        return Query(
            connection,
            """
            SELECT id, title, text, trigger_kind, country_id, partner, partner_country_id, place, from_hour, until_hour, weight, pause_years, importance
            FROM world_event ORDER BY id;
            """,
            row => new WorldEventDefinition(
                new(row.GetString(0)),
                row.GetString(1),
                row.GetString(2),
                Enum.Parse<EventTrigger>(row.GetString(3)),
                row.IsDBNull(4) ? null : new CountryId(row.GetString(4)),
                Enum.Parse<EventPartner>(row.GetString(5)),
                row.IsDBNull(6) ? null : new CountryId(row.GetString(6)),
                Enum.Parse<EventPlace>(row.GetString(7)),
                row.IsDBNull(8) ? null : new GameTime(row.GetInt64(8)),
                row.IsDBNull(9) ? null : new GameTime(row.GetInt64(9)),
                row.GetInt32(10),
                row.GetInt32(11),
                row.GetInt32(12),
                [.. conditions[row.GetString(0)]],
                [.. choices[row.GetString(0)]]));
    }

    private static void InsertEvents(SqliteConnection connection, SqliteTransaction transaction, EventRules rules)
    {
        Execute(
            connection,
            transaction,
            "INSERT INTO event_rules (id, daily_chance, decision_days) VALUES (1, $0, $1);",
            [rules.DailyChance, rules.DecisionDays]);
        Execute(
            connection,
            transaction,
            """
            INSERT INTO world_event (
                id, title, text, trigger_kind, country_id, partner, partner_country_id, place, from_hour, until_hour, weight, pause_years, importance)
            VALUES ($0, $1, $2, $3, $4, $5, $6, $7, $8, $9, $10, $11, $12);
            """,
            rules.All.Select(entry => new object[]
            {
                entry.Id.Value, entry.Title, entry.Text, entry.Trigger.ToString(), entry.Country is { } country ? country.Value : DBNull.Value,
                entry.Partner.ToString(), entry.PartnerCountry is { } partner ? partner.Value : DBNull.Value, entry.Place.ToString(),
                entry.From is { } from ? from.HoursSinceStart : DBNull.Value, entry.Until is { } until ? until.HoursSinceStart : DBNull.Value,
                entry.Weight, entry.PauseYears, entry.Importance,
            }));
        Execute(
            connection,
            transaction,
            "INSERT INTO event_condition (event_id, position, kind, value, technology_id) VALUES ($0, $1, $2, $3, $4);",
            rules.All.SelectMany(entry => entry.Conditions.Select((condition, i) => new object[]
            {
                entry.Id.Value, i, condition.Kind.ToString(), condition.Value, condition.Technology is { } technology ? technology.Value : DBNull.Value,
            })));
        Execute(
            connection,
            transaction,
            "INSERT INTO event_choice (event_id, position, label, news, weight) VALUES ($0, $1, $2, $3, $4);",
            rules.All.SelectMany(entry => entry.Choices.Select((choice, i) => new object[]
            {
                entry.Id.Value, i, choice.Label, choice.News, choice.Weight,
            })));
        Execute(
            connection,
            transaction,
            """
            INSERT INTO event_effect (event_id, choice, position, kind, amount, days, improves, next_id, country_id, party_id, form)
            VALUES ($0, $1, $2, $3, $4, $5, $6, $7, $8, $9, $10);
            """,
            rules.All.SelectMany(entry => entry.Choices.SelectMany((choice, i) => choice.Effects.Select((effect, j) => new object[]
            {
                entry.Id.Value, i, j, effect.Kind.ToString(), effect.Amount, effect.Days,
                effect.Improves is { } improves ? improves.ToString() : DBNull.Value,
                effect.Next is { } next ? next.Value : DBNull.Value, effect.Country is { } country ? country.Value : DBNull.Value,
                effect.Party is { } party ? party.Value : DBNull.Value, effect.Form is { } form ? form.ToString() : DBNull.Value,
            }))));
    }

    private static void InsertAll(
        SqliteConnection connection, SqliteTransaction transaction, WorldData world, CancellationToken cancellationToken)
    {
        Execute(
            connection,
            transaction,
            "INSERT INTO country VALUES ($0, $1, $2, $3, $4, $5, $6, $7, $8, $9, $10, $11, $12, $13, $14);",
            world.Countries.Select(country => new object[]
            {
                country.Id.Value, country.Name, country.OfficialName, country.Government,
                country.Capital.Name, country.Capital.Longitude, country.Capital.Latitude,
                country.ColorRgb, country.Playable ? 1 : 0,
                country.CapitalProvince.Value, country.Ai.Aggression, country.Ai.ExpansionFrom.HoursSinceStart,
                country.Economy.ToString(), country.Research.KnownUntil, country.Form.ToString(),
            }));
        Execute(
            connection,
            transaction,
            "INSERT INTO country_strength (country_id, position, branch) VALUES ($0, $1, $2);",
            world.Countries.SelectMany(country => country.Research.Strengths.Select(
                (branch, i) => new object[] { country.Id.Value, i, branch.ToString() })));
        Execute(
            connection,
            transaction,
            "INSERT INTO population_region (id, name) VALUES ($0, $1);",
            world.PopulationRegions.Select(region => new object[] { region.Id.Value, region.Name }));
        Execute(
            connection,
            transaction,
            "INSERT INTO population_growth (region_id, year, rate) VALUES ($0, $1, $2);",
            world.PopulationRegions.SelectMany(region => region.Growth.Select(
                growth => new object[] { region.Id.Value, growth.Year, growth.Rate })));
        Execute(
            connection,
            transaction,
            "INSERT INTO terrain (id, name, attack_penalty, vehicle_penalty, march_percent) VALUES ($0, $1, $2, $3, $4);",
            (world.Land?.Terrains ?? []).Select(terrain => new object[]
            {
                terrain.Id.Value, terrain.Name, terrain.AttackPenalty, terrain.VehiclePenalty, terrain.MarchPercent,
            }));
        Execute(
            connection,
            transaction,
            """
            INSERT INTO province (id, name, area_km2, industry, population, region_id, terrain_id, climate, fortification, formerly)
            VALUES ($0, $1, $2, $3, $4, $5, $6, $7, $8, $9);
            """,
            world.Provinces.Select(province => new object[]
            {
                province.Id.Value, province.Name, province.AreaSquareKilometres, province.Industry, province.Population,
                province.Region is { } region ? region.Value : DBNull.Value,
                province.Terrain is { } terrain ? terrain.Value : DBNull.Value,
                province.Climate, province.Fortification, province.Formerly is { } former ? former.Value : DBNull.Value,
            }));
        Execute(
            connection,
            transaction,
            "INSERT INTO good (position, id, name, price, work) VALUES ($0, $1, $2, $3, $4);",
            world.Goods.Select((good, i) => new object[] { i, good.Id.Value, good.Name, good.Price, good.Work }));
        Execute(
            connection,
            transaction,
            "INSERT INTO good_amount (purpose, owner_id, good_id, amount) VALUES ($0, $1, $2, $3);",
            world.Goods.SelectMany(good => ToRows(Input, good.Id.Value, good.Inputs))
                .Concat(world.Provinces.SelectMany(province => ToRows(Deposit, province.Id.Value, province.Deposits)))
                .Concat(world.UnitTypes.SelectMany(type => ToRows(Equipment, type.Id.Value, type.Equipment)))
                .Concat(world.UnitTypes.SelectMany(type => ToRows(DailyNeed, type.Id.Value, type.DailyNeeds)))
                .Concat(ToRows(Factory, string.Empty, world.Factory.Materials))
                .Concat(ToRows(Fortification, string.Empty, world.Land?.Fortification.Materials ?? [])));
        cancellationToken.ThrowIfCancellationRequested();
        Execute(
            connection,
            transaction,
            "INSERT INTO province_ownership (province_id, valid_from_hour, country_id) VALUES ($0, $1, $2);",
            world.Ownerships.Select(entry => new object[]
            {
                entry.Province.Value, entry.ValidFrom.HoursSinceStart, entry.Country.Value,
            }));
        Execute(
            connection,
            transaction,
            "INSERT INTO province_geometry VALUES ($0, $1);",
            world.Geometries.Select(geometry => new object[] { geometry.Province.Value, PolygonBlob.Write(geometry.Polygons) }));
        cancellationToken.ThrowIfCancellationRequested();
        Execute(
            connection,
            transaction,
            "INSERT INTO lake VALUES ($0, $1);",
            world.Lakes.Select((lake, i) => new object[] { i, PolygonBlob.Write([lake]) }));
        Execute(
            connection,
            transaction,
            """
            INSERT INTO sea_zone (position, id, name, centre_longitude, centre_latitude, polygons)
            VALUES ($0, $1, $2, $3, $4, $5);
            """,
            world.Seas.Select((zone, i) => new object[]
            {
                i, zone.Id.Value, zone.Name, zone.Centre.Longitude, zone.Centre.Latitude, PolygonBlob.Write(zone.Shapes),
            }));
        Execute(
            connection,
            transaction,
            "INSERT INTO sea_link (from_id, to_id) VALUES ($0, $1);",
            world.Seas.SelectMany(zone => zone.Links.Select(link => new object[] { zone.Id.Value, link.Value })));
        Execute(
            connection,
            transaction,
            "INSERT INTO sea_coast (zone_id, province_id) VALUES ($0, $1);",
            world.Seas.SelectMany(zone => zone.Coasts.Select(coast => new object[] { zone.Id.Value, coast.Value })));
        Execute(
            connection,
            transaction,
            "INSERT INTO strait_guard (first_id, second_id, province_id) VALUES ($0, $1, $2);",
            world.Straits.SelectMany(strait =>
                strait.Guards.Select(guard => new object[] { strait.First.Value, strait.Second.Value, guard.Value })));
        Execute(
            connection,
            transaction,
            """
            INSERT INTO unit_type (
                id, name, symbol, km_per_day, attack, defense, cost, division_name, division_short_name, soldiers,
                protection, technology_id, successor_id, range_km)
            VALUES ($0, $1, $2, $3, $4, $5, $6, $7, $8, $9, $10, $11, $12, $13);
            """,
            world.UnitTypes.Select(type => new object[]
            {
                type.Id.Value, type.Name, type.Symbol.ToString(), type.KilometresPerDay,
                type.Attack, type.Defense, type.Cost, type.DivisionName, type.DivisionShortName, type.Soldiers,
                type.Protection,
                type.Requires is { } requires ? requires.Value : DBNull.Value,
                type.Successor is { } successor ? successor.Value : DBNull.Value,
                type.Range,
            }));
        Execute(
            connection,
            transaction,
            """
            INSERT INTO division_start (id, name, short_name, unit_type_id, country_id, place_id)
            VALUES ($0, $1, $2, $3, $4, $5);
            """,
            world.Divisions.Select(division => new object[]
            {
                division.Id.Value, division.Name, division.ShortName,
                division.Type.Value, division.Owner.Value, division.Location.Value,
            }));
        Execute(
            connection,
            transaction,
            """
            INSERT INTO treaty_plan (position, kind, first_id, second_id, from_hour, until_hour)
            VALUES ($0, $1, $2, $3, $4, $5);
            """,
            world.Treaties.Select((treaty, i) => new object[]
            {
                i, treaty.Kind.ToString(), treaty.First.Value, treaty.Second.Value, treaty.From.HoursSinceStart,
                treaty.Until is { } until ? until.HoursSinceStart : DBNull.Value,
            }));
        Execute(
            connection,
            transaction,
            "INSERT INTO war_goal (position, country_id, target_id, from_hour) VALUES ($0, $1, $2, $3);",
            world.Goals.Select((goal, i) => new object[] { i, goal.Country.Value, goal.Target.Value, goal.From.HoursSinceStart }));
        if (world.Land is { } land)
        {
            Execute(
                connection,
                transaction,
                """
                INSERT INTO land (id, river_penalty, fortification_levels, fortification_penalty, fortification_cost)
                VALUES (1, $0, $1, $2, $3);
                """,
                [land.RiverPenalty, land.Fortification.MostLevels, land.Fortification.PenaltyPerLevel, land.Fortification.Cost]);
            Execute(
                connection,
                transaction,
                "INSERT INTO weather (ground, name, attack_penalty, march_percent, recovery_percent) VALUES ($0, $1, $2, $3, $4);",
                land.Weathers.Select(weather => new object[]
                {
                    weather.Ground.ToString(), weather.Name, weather.AttackPenalty, weather.MarchPercent, weather.RecoveryPercent,
                }));
            Execute(
                connection,
                transaction,
                "INSERT INTO river (first_id, second_id) VALUES ($0, $1);",
                land.Rivers.Select(river => new object[] { river.First.Value, river.Second.Value }));
        }

        if (world.Order is { } order)
        {
            Execute(
                connection,
                transaction,
                "INSERT INTO world_order (id, from_hour, great_powers) VALUES (1, $0, $1);",
                [order.From.HoursSinceStart, order.GreatPowers]);
        }

        Execute(
            connection,
            transaction,
            "INSERT INTO technology (position, id, name, text, branch, year, cost, is_national) VALUES ($0, $1, $2, $3, $4, $5, $6, $7);",
            world.Technologies.Select((technology, i) => new object[]
            {
                i, technology.Id.Value, technology.Name, technology.Text, technology.Branch.ToString(), technology.Year, technology.Cost,
                technology.IsNational,
            }));
        Execute(
            connection,
            transaction,
            "INSERT INTO technology_requirement (technology_id, position, required_id) VALUES ($0, $1, $2);",
            world.Technologies.SelectMany(technology => technology.Requires.Select(
                (required, i) => new object[] { technology.Id.Value, i, required.Value })));
        Execute(
            connection,
            transaction,
            "INSERT INTO technology_origin (technology_id, position, country_id, year) VALUES ($0, $1, $2, $3);",
            world.Technologies.SelectMany(technology => technology.Origins.Select(
                (origin, i) => new object[] { technology.Id.Value, i, origin.Country.Value, origin.Year })));
        Execute(
            connection,
            transaction,
            "INSERT INTO technology_effect (technology_id, position, kind, units, percent) VALUES ($0, $1, $2, $3, $4);",
            world.Technologies.SelectMany(technology => technology.Effects.Select((effect, i) => new object[]
            {
                technology.Id.Value, i, effect.Kind.ToString(),
                effect.Units is { } units ? units.ToString() : DBNull.Value, effect.Percent,
            })));
        if (world.Events is { } events)
        {
            InsertEvents(connection, transaction, events);
        }

        if (world.Finance is { } finance)
        {
            Execute(
                connection,
                transaction,
                """
                INSERT INTO finance_rules (
                    id, base_interest, debt_interest, crisis_interest, credit_percent, bankruptcy_percent, crisis_loss, crisis_chance)
                VALUES (1, $0, $1, $2, $3, $4, $5, $6);
                """,
                [
                    finance.BaseInterest, finance.DebtInterest, finance.CrisisInterest, finance.CreditPercent,
                    finance.BankruptcyPercent, finance.CrisisLoss, finance.CrisisChance,
                ]);
            Execute(
                connection,
                transaction,
                "INSERT INTO finance_start (country_id, debt_percent, crisis) VALUES ($0, $1, $2);",
                finance.Starts.Select(start => new object[] { start.Country.Value, start.DebtPercent, start.Crisis }));
        }

        if (world.Politics is { } politics)
        {
            InsertPolitics(connection, transaction, politics);
        }

        var colonies = world.Colonies ?? [];
        Execute(
            connection,
            transaction,
            "INSERT INTO colony (country_id, from_hour, until_hour) VALUES ($0, $1, $2);",
            colonies.Select(colony => new object[] { colony.Country.Value, colony.From.HoursSinceStart, colony.Until.HoursSinceStart }));
        Execute(
            connection,
            transaction,
            "INSERT INTO colony_province (province_id, country_id) VALUES ($0, $1);",
            colonies.SelectMany(colony => colony.Provinces.Select(province => new object[] { province.Value, colony.Country.Value })));
        Execute(
            connection,
            transaction,
            "INSERT INTO dependency_start (subject_id, overlord_id, autonomy) VALUES ($0, $1, $2);",
            (world.Dependencies ?? []).Select(entry => new object[] { entry.Subject.Value, entry.Overlord.Value, entry.Autonomy }));
    }

    private static IEnumerable<object[]> ToRows(string purpose, string owner, IReadOnlyList<GoodAmount> goods) =>
        goods.Select(entry => new object[] { purpose, owner, entry.Good.Value, entry.Amount });

    private static string? ReadMetadata(SqliteConnection connection, string key)
    {
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT value FROM metadata WHERE key = $key;";
        command.Parameters.AddWithValue("$key", key);
        return (string?)command.ExecuteScalar();
    }

    private static void WriteMetadata(SqliteConnection connection, SqliteTransaction transaction, string key, string value) =>
        Execute(connection, transaction, "INSERT OR REPLACE INTO metadata (key, value) VALUES ($0, $1);", new object[] { key, value });

    [LoggerMessage(EventId = 2002, Level = LogLevel.Information,
        Message = "Scenario imported. Id={Id} Countries={Countries} Provinces={Provinces}")]
    private partial void LogImported(string id, int countries, int provinces);
}
