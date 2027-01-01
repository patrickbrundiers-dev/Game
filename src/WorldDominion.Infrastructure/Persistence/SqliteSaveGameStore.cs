using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using WorldDominion.Application;
using WorldDominion.Contracts;
using static WorldDominion.Infrastructure.Persistence.SqliteConnections;

namespace WorldDominion.Infrastructure.Persistence;

/// <summary>Keeps each saved game as an SQLite file of its own.</summary>
public sealed partial class SqliteSaveGameStore : ISaveGameStore
{
    // The prefix also avoids file names that Windows reserves, such as CON.
    private const string Prefix = "save-";
    private const string Extension = ".wdsave";

    private readonly string _directory;
    private readonly IReadOnlyList<Migration> _migrations;
    private readonly ILogger<SqliteSaveGameStore> _logger;

    /// <summary>Uses the save format that ships with the game.</summary>
    /// <param name="directory">Where the files are. It is created when needed.</param>
    /// <param name="logger">Log.</param>
    public SqliteSaveGameStore(string directory, ILogger<SqliteSaveGameStore> logger)
    {
        _directory = Path.GetFullPath(directory);
        _migrations = Migration.LoadEmbeddedForSaves();
        _logger = logger;
    }

    /// <inheritdoc />
    public void Save(string name, GameSnapshot snapshot, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        var target = GetPath(name);
        Directory.CreateDirectory(_directory);

        // Written next to the target and moved at the end, so that an older game survives every failure.
        var temporary = target + ".tmp";
        File.Delete(temporary);
        try
        {
            Prepare(temporary, cancellationToken);
            using (var connection = Open(temporary))
            {
                using var transaction = connection.BeginTransaction();
                Write(connection, transaction, snapshot);
                cancellationToken.ThrowIfCancellationRequested();
                transaction.Commit();
            }

            File.Move(temporary, target, overwrite: true);
        }
        finally
        {
            File.Delete(temporary);
        }

        LogSaved(name, snapshot.Time);
    }

    /// <inheritdoc />
    public GameSnapshot Load(string name, CancellationToken cancellationToken = default)
    {
        var source = GetPath(name);
        if (!File.Exists(source))
        {
            throw new SaveGameException($"There is no saved game '{name}'.");
        }

        // Older files are migrated as a copy. The original stays usable for the version that wrote it.
        var copy = Path.Combine(Path.GetTempPath(), $"wd-{Guid.NewGuid():N}{Extension}");
        try
        {
            File.Copy(source, copy);
            Prepare(copy, cancellationToken);
            using var connection = Open(copy);
            var snapshot = Read(connection);
            LogLoaded(name, snapshot.Time);
            return snapshot;
        }
        catch (Exception exception) when (exception
            is SqliteException or DatabaseSchemaException or ArgumentException or InvalidCastException or InvalidOperationException)
        {
            throw new SaveGameException($"The saved game '{name}' cannot be read: {exception.Message}", exception);
        }
        finally
        {
            File.Delete(copy);
        }
    }

    /// <inheritdoc />
    public IReadOnlyList<SaveGameInfo> List() => !Directory.Exists(_directory)
        ? []
        : [.. new DirectoryInfo(_directory).EnumerateFiles($"{Prefix}*{Extension}")
            .Select(file => new SaveGameInfo(file.Name[Prefix.Length..^Extension.Length], file.LastWriteTime))
            .Where(save => SaveGameName.IsValid(save.Name))
            .OrderByDescending(save => save.SavedAt).ThenBy(save => save.Name, StringComparer.Ordinal)];

    private string GetPath(string name) => SaveGameName.IsValid(name)
        ? Path.Combine(_directory, $"{Prefix}{name}{Extension}")
        : throw new ArgumentException($"'{name}' is not a valid name for a saved game.", nameof(name));

    private void Prepare(string path, CancellationToken cancellationToken) =>
        new SqliteDatabaseInitializer(
            path,
            _migrations,
            NullLogger<SqliteDatabaseInitializer>.Instance,
            SqliteDatabaseInitializer.SaveGameApplicationId).Initialize(cancellationToken);

    private static void Write(SqliteConnection connection, SqliteTransaction transaction, GameSnapshot snapshot)
    {
        Execute(
            connection,
            transaction,
            """
            INSERT INTO game (id, scenario_id, hour, player_id, next_division_id, next_army_group_id, lacks_fleets, lacks_air_forces,
                lacks_dependencies, soot)
            VALUES (1, $0, $1, $2, $3, $4, $5, $6, $7, $8);
            """,
            [
                snapshot.ScenarioId, snapshot.Time.HoursSinceStart, snapshot.Player.Value,
                snapshot.NextDivision.Value, snapshot.NextArmyGroup.Value, snapshot.LacksFleets ? 1 : 0,
                snapshot.LacksAirForces ? 1 : 0,
                snapshot.Dependencies is null ? 1 : 0,
                snapshot.Nuclear?.Soot ?? 0,
            ]);
        Execute(
            connection,
            transaction,
            "INSERT INTO province_owner (province_id, country_id, controller_id) VALUES ($0, $1, $2);",
            snapshot.Owners.Select(owner => new object[] { owner.Province.Value, owner.Country.Value, owner.Controller.Value }));
        if (snapshot.Events is { } events)
        {
            WriteEvents(connection, transaction, events);
        }

        Execute(
            connection,
            transaction,
            """
            INSERT INTO politics (
                country_id, form, ruling_id, satisfaction, weariness, new_fallen, policy, next_election_hour, form_since_hour,
                ruling_since_hour)
            VALUES ($0, $1, $2, $3, $4, $5, $6, $7, $8, $9);
            """,
            (snapshot.Politics ?? []).Select(entry => new object[]
            {
                entry.Country.Value, entry.Form.ToString(), entry.Ruling.Value, entry.Satisfaction, entry.Weariness, entry.NewFallen,
                entry.Policy.ToString(), entry.NextElection is { } next ? next.HoursSinceStart : DBNull.Value,
                entry.FormSince is { } since ? since.HoursSinceStart : DBNull.Value,
                entry.RulingSince is { } ruling ? ruling.HoursSinceStart : DBNull.Value,
            }));
        Execute(
            connection,
            transaction,
            "INSERT INTO politics_support (country_id, party_id, permille) VALUES ($0, $1, $2);",
            (snapshot.Politics ?? []).SelectMany(entry => entry.Support.Select(
                support => new object[] { entry.Country.Value, support.Party.Value, support.Permille })));

        Execute(
            connection,
            transaction,
            "INSERT INTO war (first_country_id, second_country_id, since_hour) VALUES ($0, $1, $2);",
            snapshot.Wars.Select(war => new object[] { war.First.Value, war.Second.Value, war.Since.HoursSinceStart }));
        Execute(
            connection,
            transaction,
            "INSERT INTO treaty (kind, first_country_id, second_country_id, until_hour) VALUES ($0, $1, $2, $3);",
            snapshot.Treaties.Select(treaty => new object[]
            {
                treaty.Kind.ToString(), treaty.First.Value, treaty.Second.Value,
                treaty.Until is { } until ? until.HoursSinceStart : DBNull.Value,
            }));
        Execute(
            connection,
            transaction,
            "INSERT INTO offer (kind, from_country_id, to_country_id, expires_hour, until_hour) VALUES ($0, $1, $2, $3, $4);",
            snapshot.Offers.Select(offer => new object[]
            {
                offer.Kind.ToString(), offer.From.Value, offer.To.Value, offer.Expires.HoursSinceStart,
                offer.Until is { } until ? until.HoursSinceStart : DBNull.Value,
            }));
        Execute(
            connection,
            transaction,
            "INSERT INTO memory (holder_id, about_id, kind, since_hour) VALUES ($0, $1, $2, $3);",
            snapshot.Memories.Select(memory => new object[]
            {
                memory.Holder.Value, memory.About.Value, memory.Kind.ToString(), memory.Since.HoursSinceStart,
            }));
        Execute(
            connection,
            transaction,
            "INSERT INTO unrest (country_id, points) VALUES ($0, $1);",
            snapshot.Unrest.Select(entry => new object[] { entry.Country.Value, entry.Points }));
        Execute(
            connection,
            transaction,
            "INSERT INTO army_group (id, country_id, number, order_name, target_country_id) VALUES ($0, $1, $2, $3, $4);",
            snapshot.ArmyGroups.Select(group => new object[]
            {
                group.Id.Value, group.Owner.Value, group.Number, group.Order.ToString(),
                group.Target is { } target ? target.Value : DBNull.Value,
            }));
        Execute(
            connection,
            transaction,
            """
            INSERT INTO economy (
                country_id, formed_divisions, mode, mode_since_hour, construction_percent, money, fallen, lacks_fuel,
                modernisation_percent, modernisation_work, social, science, social_level, science_level, mourned,
                debt, borrows_when_short, no_credit_until_hour, crisis, crisis_peak, crisis_policy, last_crisis_hour)
            VALUES ($0, $1, $2, $3, $4, $5, $6, $7, $8, $9, $10, $11, $12, $13, $14, $15, $16, $17, $18, $19, $20, $21);
            """,
            snapshot.Economies.Select(entry => new object[]
            {
                entry.Country.Value, entry.FormedDivisions, entry.Mode.ToString(),
                entry.ModeSince is { } since ? since.HoursSinceStart : DBNull.Value,
                entry.ConstructionPercent, entry.Money, entry.Fallen, entry.LacksFuel ? 1 : 0,
                entry.ModernisationPercent, entry.ModernisationWork,
                entry.Spending.Social, entry.Spending.Science, entry.Spending.SocialLevel, entry.Spending.ScienceLevel, entry.Mourned,
                entry.Finances.Debt, entry.Finances.BorrowsWhenShort ? 1 : 0,
                entry.Finances.NoCreditUntil is { } until ? until.HoursSinceStart : DBNull.Value,
                entry.Finances.Crisis, entry.Finances.CrisisPeak, entry.Finances.Policy.ToString(),
                entry.Finances.LastCrisis is { } last ? last.HoursSinceStart : DBNull.Value,
            }));
        Execute(
            connection,
            transaction,
            "INSERT INTO research (country_id, is_automatic) VALUES ($0, $1);",
            snapshot.Research.Select(entry => new object[] { entry.Country.Value, entry.IsAutomatic ? 1 : 0 }));
        Execute(
            connection,
            transaction,
            "INSERT INTO research_known (country_id, technology_id) VALUES ($0, $1);",
            snapshot.Research.SelectMany(entry => entry.Known.Select(technology => new object[] { entry.Country.Value, technology.Value })));
        Execute(
            connection,
            transaction,
            "INSERT INTO research_progress (country_id, technology_id, points) VALUES ($0, $1, $2);",
            snapshot.Research.SelectMany(entry => entry.Progress.Select(
                item => new object[] { entry.Country.Value, item.Technology.Value, item.Points })));
        Execute(
            connection,
            transaction,
            "INSERT INTO research_queue (country_id, position, technology_id) VALUES ($0, $1, $2);",
            snapshot.Research.SelectMany(entry => entry.Queue.Select(
                (technology, position) => new object[] { entry.Country.Value, position, technology.Value })));
        Execute(
            connection,
            transaction,
            """
            INSERT INTO economy_good (country_id, good_id, stock, usage, may_import, may_export)
            VALUES ($0, $1, $2, $3, $4, $5);
            """,
            snapshot.Economies.SelectMany(entry => entry.Goods.Select(good => new object[]
            {
                entry.Country.Value, good.Good.Value, good.Stock, good.Usage, good.MayImport ? 1 : 0, good.MayExport ? 1 : 0,
            })));
        Execute(
            connection,
            transaction,
            "INSERT INTO division_queue (country_id, position, unit_type_id, progress) VALUES ($0, $1, $2, $3);",
            snapshot.Economies.SelectMany(entry => entry.Queue.Select(
                (item, position) => new object[] { entry.Country.Value, position, item.Type.Value, item.Progress })));
        Execute(
            connection,
            transaction,
            "INSERT INTO construction_queue (country_id, position, province_id, progress, is_fortification) VALUES ($0, $1, $2, $3, $4);",
            snapshot.Economies.SelectMany(entry => entry.Construction.Select(
                (item, position) => new object[] { entry.Country.Value, position, item.Province.Value, item.Progress, item.IsFortification ? 1 : 0 })));
        Execute(
            connection,
            transaction,
            "INSERT INTO province_factories (province_id, count) VALUES ($0, $1);",
            snapshot.Factories.Select(entry => new object[] { entry.Province.Value, entry.Count }));
        Execute(
            connection,
            transaction,
            """
            INSERT INTO division (
                id, name, short_name, unit_type_id, country_id, place_id, stage_hours_left,
                strength, organisation, is_retreating, army_group_id, mission, origin_id)
            VALUES ($0, $1, $2, $3, $4, $5, $6, $7, $8, $9, $10, $11, $12);
            """,
            snapshot.Divisions.Select(division => new object[]
            {
                division.Id.Value, division.Name, division.ShortName, division.Type.Value,
                division.Owner.Value, division.Location.Value, division.StageHoursLeft,
                division.Strength, division.Organisation, division.IsRetreating ? 1 : 0,
                division.ArmyGroup is { } group ? group.Value : DBNull.Value,
                division.Mission.ToString(),
                division.Origin is { } origin ? origin.Value : DBNull.Value,
            }));
        Execute(
            connection,
            transaction,
            "INSERT INTO province_damage (province_id, permille) VALUES ($0, $1);",
            snapshot.Damage.Select(entry => new object[] { entry.Province.Value, entry.Permille }));
        Execute(
            connection,
            transaction,
            "INSERT INTO province_population (province_id, count) VALUES ($0, $1);",
            snapshot.Populations.Select(entry => new object[] { entry.Province.Value, entry.Count }));
        Execute(
            connection,
            transaction,
            "INSERT INTO province_fortification (province_id, level) VALUES ($0, $1);",
            snapshot.Fortifications.Select(entry => new object[] { entry.Province.Value, entry.Level }));
        Execute(
            connection,
            transaction,
            "INSERT INTO peace_conference (loser_id, victor_id, ends_hour) VALUES ($0, $1, $2);",
            snapshot.Conferences.Select(entry => new object[] { entry.Loser.Value, entry.Victor.Value, entry.Ends.HoursSinceStart }));
        Execute(
            connection,
            transaction,
            "INSERT INTO peace_conference_partner (loser_id, victor_id, country_id) VALUES ($0, $1, $2);",
            snapshot.Conferences.SelectMany(entry => entry.Partners.Select(
                partner => new object[] { entry.Loser.Value, entry.Victor.Value, partner.Value })));
        Execute(
            connection,
            transaction,
            "INSERT INTO peace_conference_province (loser_id, victor_id, province_id) VALUES ($0, $1, $2);",
            snapshot.Conferences.SelectMany(entry => entry.Provinces.Select(
                province => new object[] { entry.Loser.Value, entry.Victor.Value, province.Value })));
        Execute(
            connection,
            transaction,
            "INSERT INTO dependency (subject_id, overlord_id, since_hour, autonomy) VALUES ($0, $1, $2, $3);",
            (snapshot.Dependencies ?? []).Select(entry => new object[]
            {
                entry.Subject.Value, entry.Overlord.Value, entry.Since.HoursSinceStart, entry.Autonomy,
            }));
        Execute(
            connection,
            transaction,
            """
            INSERT INTO foreign_support (supporter_id, recipient_id, since_hour, money_percent, arms_percent, tension, money, arms)
            VALUES ($0, $1, $2, $3, $4, $5, $6, $7);
            """,
            (snapshot.Supports ?? []).Select(entry => new object[]
            {
                entry.Supporter.Value, entry.Recipient.Value, entry.Since.HoursSinceStart, entry.MoneyPercent, entry.ArmsPercent,
                entry.Tension, entry.Money, entry.Arms,
            }));
        Execute(
            connection,
            transaction,
            """
            INSERT INTO ally_wish (from_id, to_id, kind, state, until_hour, province_id, percent, start_hour, has_from_come, has_to_come)
            VALUES ($0, $1, $2, $3, $4, $5, $6, $7, $8, $9);
            """,
            (snapshot.Wishes ?? []).Select(entry => new object[]
            {
                entry.From.Value, entry.To.Value, entry.Kind.ToString(), entry.State.ToString(), entry.Until.HoursSinceStart,
                entry.Province?.Value ?? (object)DBNull.Value, entry.Percent, entry.Start?.HoursSinceStart ?? (object)DBNull.Value,
                entry.HasFromCome ? 1 : 0, entry.HasToCome ? 1 : 0,
            }));
        Execute(
            connection,
            transaction,
            """
            INSERT INTO nuclear_force (country_id, percent, has_plants, work, warheads, retaliates, is_known, shock)
            VALUES ($0, $1, $2, $3, $4, $5, $6, $7);
            """,
            (snapshot.Nuclear?.Forces ?? []).Select(entry => new object[]
            {
                entry.Country.Value, entry.Percent, entry.HasPlants ? 1 : 0, entry.Work, entry.Warheads, entry.Retaliates ? 1 : 0,
                entry.IsKnown ? 1 : 0, entry.Shock,
            }));
        Execute(
            connection,
            transaction,
            "INSERT INTO province_fallout (province_id, permille) VALUES ($0, $1);",
            (snapshot.Nuclear?.Fallout ?? []).Select(entry => new object[] { entry.Province.Value, entry.Permille }));
        Execute(
            connection,
            transaction,
            "INSERT INTO founded_country (country_id, since_hour) VALUES ($0, $1);",
            (snapshot.Founded ?? []).Select(entry => new object[] { entry.Country.Value, entry.Since.HoursSinceStart }));
        Execute(
            connection,
            transaction,
            "INSERT INTO peace_duty (country_id, to_id, percent, is_disarmed, until_hour) VALUES ($0, $1, $2, $3, $4);",
            snapshot.Duties.Select(duty => new object[]
            {
                duty.Country.Value, duty.To.Value, duty.Percent, duty.IsDisarmed ? 1 : 0, duty.Until.HoursSinceStart,
            }));
        Execute(
            connection,
            transaction,
            "INSERT INTO division_path (division_id, step, place_id) VALUES ($0, $1, $2);",
            snapshot.Divisions.SelectMany(division => division.Path.Select(
                (place, step) => new object[] { division.Id.Value, step, place.Value })));
    }

    private static GameSnapshot Read(SqliteConnection connection)
    {
        var paths = Query(
                connection,
                "SELECT division_id, place_id FROM division_path ORDER BY division_id, step;",
                row => (Division: row.GetInt32(0), Place: new PlaceId(row.GetString(1))))
            .ToLookup(row => row.Division, row => row.Place);
        var owners = Query(
            connection,
            "SELECT province_id, country_id, controller_id FROM province_owner ORDER BY province_id;",
            row => new ProvinceOwner(new(row.GetString(0)), new(row.GetString(1)), new(row.GetString(2))));
        var divisions = Query(
            connection,
            """
            SELECT id, name, short_name, unit_type_id, country_id, place_id, stage_hours_left,
                strength, organisation, is_retreating, army_group_id, mission, origin_id
            FROM division ORDER BY id;
            """,
            row => new DivisionSnapshot(
                new(row.GetInt32(0)),
                row.GetString(1),
                row.GetString(2),
                new(row.GetString(3)),
                new(row.GetString(4)),
                new(row.GetString(5)),
                [.. paths[row.GetInt32(0)]],
                row.GetInt32(6),
                row.GetInt32(7),
                row.GetInt32(8),
                row.GetBoolean(9),
                row.IsDBNull(10) ? null : new ArmyGroupId(row.GetInt32(10)),
                Enum.Parse<AirMission>(row.GetString(11)),
                row.IsDBNull(12) ? null : new CountryId(row.GetString(12))));
        var wars = Query(
            connection,
            "SELECT first_country_id, second_country_id, since_hour FROM war ORDER BY first_country_id, second_country_id;",
            row => new War(new(row.GetString(0)), new(row.GetString(1)), new GameTime(row.GetInt64(2))));
        var treaties = Query(
            connection,
            "SELECT kind, first_country_id, second_country_id, until_hour FROM treaty;",
            row => new Treaty(
                Enum.Parse<TreatyKind>(row.GetString(0)),
                new(row.GetString(1)),
                new(row.GetString(2)),
                row.IsDBNull(3) ? null : new GameTime(row.GetInt64(3))));
        var offers = Query(
            connection,
            "SELECT kind, from_country_id, to_country_id, expires_hour, until_hour FROM offer;",
            row => new DiplomaticOffer(
                Enum.Parse<OfferKind>(row.GetString(0)),
                new(row.GetString(1)),
                new(row.GetString(2)),
                new GameTime(row.GetInt64(3)),
                row.IsDBNull(4) ? null : new GameTime(row.GetInt64(4))));
        var groups = Query(
            connection,
            "SELECT id, country_id, number, order_name, target_country_id FROM army_group ORDER BY id;",
            row => new ArmyGroupSnapshot(
                new(row.GetInt32(0)),
                new(row.GetString(1)),
                row.GetInt32(2),
                Enum.Parse<ArmyGroupOrder>(row.GetString(3)),
                row.IsDBNull(4) ? null : new CountryId(row.GetString(4))));
        var queues = Query(
                connection,
                "SELECT country_id, unit_type_id, progress FROM division_queue ORDER BY country_id, position;",
                row => (Country: row.GetString(0), Item: new ProductionItem(new(row.GetString(1)), row.GetInt64(2))))
            .ToLookup(row => row.Country, row => row.Item);
        var construction = Query(
                connection,
                "SELECT country_id, province_id, progress, is_fortification FROM construction_queue ORDER BY country_id, position;",
                row => (Country: row.GetString(0), Item: new ConstructionItem(new(row.GetString(1)), row.GetInt64(2), row.GetBoolean(3))))
            .ToLookup(row => row.Country, row => row.Item);
        var goods = Query(
                connection,
                "SELECT country_id, good_id, stock, usage, may_import, may_export FROM economy_good ORDER BY country_id, good_id;",
                row => (Country: row.GetString(0), Good: new GoodSnapshot(
                    new(row.GetString(1)), row.GetInt64(2), row.GetInt64(3), row.GetBoolean(4), row.GetBoolean(5))))
            .ToLookup(row => row.Country, row => row.Good);
        var economies = Query(
            connection,
            """
            SELECT country_id, formed_divisions, mode, mode_since_hour, construction_percent, money, fallen, lacks_fuel,
                modernisation_percent, modernisation_work, social, science, social_level, science_level, mourned,
                debt, borrows_when_short, no_credit_until_hour, crisis, crisis_peak, crisis_policy, last_crisis_hour
            FROM economy ORDER BY country_id;
            """,
            row => new EconomySnapshot(
                new(row.GetString(0)),
                row.GetInt32(1),
                Enum.Parse<EconomyMode>(row.GetString(2)),
                row.IsDBNull(3) ? null : new GameTime(row.GetInt64(3)),
                row.GetInt32(4),
                row.GetInt64(5),
                row.GetInt64(6),
                row.GetBoolean(7),
                row.GetInt32(8),
                row.GetInt64(9),
                [.. queues[row.GetString(0)]],
                [.. construction[row.GetString(0)]],
                [.. goods[row.GetString(0)]],
                new Spending(row.GetInt32(10), row.GetInt32(11), row.GetInt32(12), row.GetInt32(13)),
                row.GetInt64(14),
                new Finances(
                    row.GetInt64(15),
                    row.GetBoolean(16),
                    row.IsDBNull(17) ? null : new GameTime(row.GetInt64(17)),
                    row.GetInt32(18),
                    row.GetInt32(19),
                    Enum.Parse<CrisisPolicy>(row.GetString(20)),
                    row.IsDBNull(21) ? null : new GameTime(row.GetInt64(21)))));
        var factories = Query(
            connection,
            "SELECT province_id, count FROM province_factories ORDER BY province_id;",
            row => new ProvinceFactories(new(row.GetString(0)), row.GetInt32(1)));
        var known = Query(
                connection,
                "SELECT country_id, technology_id FROM research_known ORDER BY country_id, technology_id;",
                row => (Country: row.GetString(0), Technology: new TechnologyId(row.GetString(1))))
            .ToLookup(row => row.Country, row => row.Technology);
        var progress = Query(
                connection,
                "SELECT country_id, technology_id, points FROM research_progress ORDER BY country_id, technology_id;",
                row => (Country: row.GetString(0), Item: new TechnologyProgress(new(row.GetString(1)), row.GetInt64(2))))
            .ToLookup(row => row.Country, row => row.Item);
        var plans = Query(
                connection,
                "SELECT country_id, technology_id FROM research_queue ORDER BY country_id, position;",
                row => (Country: row.GetString(0), Technology: new TechnologyId(row.GetString(1))))
            .ToLookup(row => row.Country, row => row.Technology);
        var research = Query(
            connection,
            "SELECT country_id, is_automatic FROM research ORDER BY country_id;",
            row => new ResearchSnapshot(
                new(row.GetString(0)),
                row.GetBoolean(1),
                [.. known[row.GetString(0)]],
                [.. progress[row.GetString(0)]],
                [.. plans[row.GetString(0)]]));
        var memories = Query(
            connection,
            "SELECT holder_id, about_id, kind, since_hour FROM memory;",
            row => new Memory(
                new(row.GetString(0)), new(row.GetString(1)), Enum.Parse<MemoryKind>(row.GetString(2)), new GameTime(row.GetInt64(3))));
        var unrest = Query(
            connection,
            "SELECT country_id, points FROM unrest ORDER BY country_id;",
            row => new Unrest(new(row.GetString(0)), row.GetInt32(1)));
        var damage = Query(
            connection,
            "SELECT province_id, permille FROM province_damage ORDER BY province_id;",
            row => new ProvinceDamage(new(row.GetString(0)), row.GetInt32(1)));
        var populations = Query(
            connection,
            "SELECT province_id, count FROM province_population ORDER BY province_id;",
            row => new ProvincePopulation(new(row.GetString(0)), row.GetInt64(1)));
        var fortifications = Query(
            connection,
            "SELECT province_id, level FROM province_fortification ORDER BY province_id;",
            row => new ProvinceFortification(new(row.GetString(0)), row.GetInt32(1)));
        var partners = Query(
                connection,
                "SELECT loser_id, victor_id, country_id FROM peace_conference_partner;",
                row => (Key: (row.GetString(0), row.GetString(1)), Country: new CountryId(row.GetString(2))))
            .ToLookup(row => row.Key, row => row.Country);
        var taken = Query(
                connection,
                "SELECT loser_id, victor_id, province_id FROM peace_conference_province;",
                row => (Key: (row.GetString(0), row.GetString(1)), Province: new ProvinceId(row.GetString(2))))
            .ToLookup(row => row.Key, row => row.Province);
        var conferences = Query(
            connection,
            "SELECT loser_id, victor_id, ends_hour FROM peace_conference;",
            row => new PeaceConference(
                new(row.GetString(0)),
                new(row.GetString(1)),
                new GameTime(row.GetInt64(2)),
                [.. partners[(row.GetString(0), row.GetString(1))].Order()],
                [.. taken[(row.GetString(0), row.GetString(1))].Order()]));
        var duties = Query(
            connection,
            "SELECT country_id, to_id, percent, is_disarmed, until_hour FROM peace_duty;",
            row => new PeaceDuty(
                new(row.GetString(0)), new(row.GetString(1)), row.GetInt32(2), row.GetBoolean(3), new GameTime(row.GetInt64(4))));
        var dependencies = Query(
            connection,
            "SELECT subject_id, overlord_id, since_hour, autonomy FROM dependency ORDER BY subject_id;",
            row => new Dependency(new(row.GetString(0)), new(row.GetString(1)), new GameTime(row.GetInt64(2)), row.GetInt32(3)));
        var supports = Query(
            connection,
            """
            SELECT supporter_id, recipient_id, since_hour, money_percent, arms_percent, tension, money, arms
            FROM foreign_support ORDER BY supporter_id, recipient_id;
            """,
            row => new ForeignSupport(
                new(row.GetString(0)), new(row.GetString(1)), new GameTime(row.GetInt64(2)), row.GetInt32(3), row.GetInt32(4), row.GetInt32(5),
                row.GetInt64(6), row.GetInt64(7)));
        var wishes = Query(
            connection,
            """
            SELECT from_id, to_id, kind, state, until_hour, province_id, percent, start_hour, has_from_come, has_to_come
            FROM ally_wish ORDER BY from_id, to_id, kind;
            """,
            row => new AllyWish(
                new(row.GetString(0)), new(row.GetString(1)), Enum.Parse<WishKind>(row.GetString(2)), Enum.Parse<WishState>(row.GetString(3)),
                new GameTime(row.GetInt64(4)), row.IsDBNull(5) ? null : new ProvinceId(row.GetString(5)), row.GetInt32(6),
                row.IsDBNull(7) ? null : new GameTime(row.GetInt64(7)), row.GetBoolean(8), row.GetBoolean(9)));
        var forces = Query(
            connection,
            "SELECT country_id, percent, has_plants, work, warheads, retaliates, is_known, shock FROM nuclear_force ORDER BY country_id;",
            row => new NuclearForce(
                new(row.GetString(0)), row.GetInt32(1), row.GetBoolean(2), row.GetInt64(3), row.GetInt32(4), row.GetBoolean(5), row.GetBoolean(6),
                row.GetInt32(7)));
        var fallout = Query(
            connection,
            "SELECT province_id, permille FROM province_fallout ORDER BY province_id;",
            row => new ProvinceFallout(new(row.GetString(0)), row.GetInt32(1)));
        var founded = Query(
            connection,
            "SELECT country_id, since_hour FROM founded_country ORDER BY country_id;",
            row => new FoundedCountry(new(row.GetString(0)), new GameTime(row.GetInt64(1))));
        return Query(
                connection,
                "SELECT scenario_id, hour, player_id, next_division_id, next_army_group_id, lacks_fleets, lacks_air_forces, lacks_dependencies, soot FROM game;",
                row => new GameSnapshot(
                    row.GetString(0),
                    new GameTime(row.GetInt64(1)),
                    new(row.GetString(2)),
                    owners,
                    divisions,
                    new(row.GetInt32(3)),
                    wars,
                    groups,
                    new(row.GetInt32(4)),
                    economies,
                    [.. treaties.OrderBy(treaty => treaty.First).ThenBy(treaty => treaty.Second).ThenBy(treaty => treaty.Kind)],
                    [.. offers.OrderBy(offer => offer.From).ThenBy(offer => offer.To).ThenBy(offer => offer.Kind)],
                    factories,
                    research,
                    [.. memories.OrderBy(memory => memory.Holder).ThenBy(memory => memory.About).ThenBy(memory => memory.Kind)],
                    unrest,
                    damage,
                    populations,
                    fortifications,
                    [.. conferences.OrderBy(entry => entry.Loser).ThenBy(entry => entry.Victor)],
                    [.. duties.OrderBy(duty => duty.Country).ThenBy(duty => duty.To)],
                    ReadEvents(connection),
                    row.GetBoolean(5),
                    row.GetBoolean(6),
                    ReadPolitics(connection),
                    founded,
                    row.GetBoolean(7) ? null : dependencies,
                    supports,
                    forces.Count == 0 && fallout.Count == 0 && row.GetInt32(8) == 0 ? null : new NuclearSnapshot(forces, fallout, row.GetInt32(8)),
                    wishes))
            .Single();
    }

    private static List<Politics>? ReadPolitics(SqliteConnection connection)
    {
        var support = Query(
                connection,
                "SELECT country_id, party_id, permille FROM politics_support ORDER BY country_id, party_id;",
                row => (Country: row.GetString(0), Support: new PartySupport(new(row.GetString(1)), row.GetInt32(2))))
            .ToLookup(row => row.Country, row => row.Support);
        var all = Query(
            connection,
            """
            SELECT country_id, form, ruling_id, satisfaction, weariness, new_fallen, policy, next_election_hour, form_since_hour,
                ruling_since_hour
            FROM politics ORDER BY country_id;
            """,
            row => new Politics(
                new(row.GetString(0)),
                Enum.Parse<GovernmentForm>(row.GetString(1)),
                new(row.GetString(2)),
                row.IsDBNull(9) ? null : new GameTime(row.GetInt64(9)),
                row.GetInt32(3),
                row.GetInt32(4),
                row.GetInt64(5),
                Enum.Parse<DomesticPolicy>(row.GetString(6)),
                row.IsDBNull(7) ? null : new GameTime(row.GetInt64(7)),
                row.IsDBNull(8) ? null : new GameTime(row.GetInt64(8)),
                [.. support[row.GetString(0)]]));
        return all.Count == 0 ? null : all;
    }

    private static EventSnapshot? ReadEvents(SqliteConnection connection) => Query(
        connection,
        "SELECT random FROM event_state;",
        state => new EventSnapshot(
            state.GetInt64(0),
            Query(
                connection,
                "SELECT event_id, country_id, partner_id, province_id, ends_hour FROM open_event ORDER BY country_id, event_id;",
                row => new OpenEvent(
                    new(row.GetString(0)),
                    new(row.GetString(1)),
                    row.IsDBNull(2) ? null : new CountryId(row.GetString(2)),
                    row.IsDBNull(3) ? null : new ProvinceId(row.GetString(3)),
                    new GameTime(row.GetInt64(4)))),
            Query(
                connection,
                "SELECT event_id, country_id, partner_id, due_hour FROM planned_event ORDER BY position;",
                row => new PlannedEvent(new(row.GetString(0)), new(row.GetString(1)), new(row.GetString(2)), new GameTime(row.GetInt64(3)))),
            Query(
                connection,
                "SELECT event_id, country_id, hour FROM past_event ORDER BY event_id, country_id;",
                row => new PastEvent(new(row.GetString(0)), new(row.GetString(1)), new GameTime(row.GetInt64(2)))),
            Query(
                connection,
                "SELECT country_id, kind, percent, until_hour, event_id FROM temporary_improvement ORDER BY position;",
                row => new TemporaryImprovement(
                    new(row.GetString(0)), Enum.Parse<ResearchEffectKind>(row.GetString(1)), row.GetInt32(2), new GameTime(row.GetInt64(3)), new(row.GetString(4)))),
            Query(
                connection,
                "SELECT hour, kind, importance, first_id, second_id, subject, number, province_id FROM news ORDER BY position;",
                row => new NewsItem(
                    new GameTime(row.GetInt64(0)),
                    Enum.Parse<NewsKind>(row.GetString(1)),
                    row.GetInt32(2),
                    new(row.GetString(3)),
                    row.IsDBNull(4) ? null : new CountryId(row.GetString(4)),
                    row.IsDBNull(5) ? null : row.GetString(5),
                    row.GetInt32(6),
                    row.IsDBNull(7) ? null : new ProvinceId(row.GetString(7)))))).SingleOrDefault();

    private static void WriteEvents(SqliteConnection connection, SqliteTransaction transaction, EventSnapshot events)
    {
        Execute(connection, transaction, "INSERT INTO event_state (id, random) VALUES (1, $0);", [events.Random]);
        Execute(
            connection,
            transaction,
            "INSERT INTO open_event (event_id, country_id, partner_id, province_id, ends_hour) VALUES ($0, $1, $2, $3, $4);",
            events.Open.Select(open => new object[]
            {
                open.Event.Value, open.Country.Value, open.Partner is { } partner ? partner.Value : DBNull.Value,
                open.Province is { } province ? province.Value : DBNull.Value, open.Ends.HoursSinceStart,
            }));
        Execute(
            connection,
            transaction,
            "INSERT INTO planned_event (position, event_id, country_id, partner_id, due_hour) VALUES ($0, $1, $2, $3, $4);",
            events.Planned.Select((planned, i) => new object[]
            {
                i, planned.Event.Value, planned.Country.Value, planned.Partner.Value, planned.Due.HoursSinceStart,
            }));
        Execute(
            connection,
            transaction,
            "INSERT INTO past_event (event_id, country_id, hour) VALUES ($0, $1, $2);",
            events.Past.Select(past => new object[] { past.Event.Value, past.Country.Value, past.Time.HoursSinceStart }));
        Execute(
            connection,
            transaction,
            "INSERT INTO temporary_improvement (position, country_id, kind, percent, until_hour, event_id) VALUES ($0, $1, $2, $3, $4, $5);",
            events.Improvements.Select((improvement, i) => new object[]
            {
                i, improvement.Country.Value, improvement.Kind.ToString(), improvement.Percent, improvement.Until.HoursSinceStart, improvement.Source.Value,
            }));
        Execute(
            connection,
            transaction,
            """
            INSERT INTO news (position, hour, kind, importance, first_id, second_id, subject, number, province_id)
            VALUES ($0, $1, $2, $3, $4, $5, $6, $7, $8);
            """,
            events.News.Select((item, i) => new object[]
            {
                i, item.Time.HoursSinceStart, item.Kind.ToString(), item.Importance, item.First.Value,
                item.Second is { } second ? second.Value : DBNull.Value, item.Subject is { } subject ? subject : DBNull.Value, item.Number,
                item.Province is { } province ? province.Value : DBNull.Value,
            }));
    }

    [LoggerMessage(EventId = 2003, Level = LogLevel.Information, Message = "Game saved. Name={Name} GameTime={GameTime}")]
    private partial void LogSaved(string name, GameTime gameTime);

    [LoggerMessage(EventId = 2004, Level = LogLevel.Information, Message = "Game loaded. Name={Name} GameTime={GameTime}")]
    private partial void LogLoaded(string name, GameTime gameTime);
}
