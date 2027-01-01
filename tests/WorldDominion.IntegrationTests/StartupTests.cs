using System.Runtime.CompilerServices;
using Microsoft.Extensions.Logging.Abstractions;
using WorldDominion.Application;
using WorldDominion.Application.Map;
using WorldDominion.Contracts;
using WorldDominion.Infrastructure.Persistence;

namespace WorldDominion.IntegrationTests;

/// <summary>Starts the game with the scenario that ships with it.</summary>
public sealed class StartupTests : IDisposable
{
    // Chance is part of the game: with some seeds a coup topples the German government in 1933 (49 is one), and history takes another course.
    private const long Seed = 1;

    private readonly TempDirectory _directory = new();

    public void Dispose() => _directory.Dispose();

    [Fact]
    public void Game_starts_on_a_new_and_on_an_existing_database()
    {
        var first = Start();
        var second = Start();

        Assert.Equal(Migration.LoadEmbedded().Count, first.SchemaVersion);
        Assert.Equal(GameTime.Start, first.CurrentTime);
        Assert.Equivalent(first.Countries, second.Countries, strict: true);
        Assert.Equal(first.Geometries.Count, second.Geometries.Count);
    }

    [Theory]
    [InlineData("Berlin", 13.40, 52.52, "country.germany")]
    [InlineData("Saarbrücken", 7.00, 49.24, "country.saar")]
    [InlineData("Breslau", 17.03, 51.11, "country.germany")]
    [InlineData("Königsberg", 20.51, 54.71, "country.germany")]
    [InlineData("Gleiwitz", 18.67, 50.29, "country.germany")]
    [InlineData("Kattowitz", 19.02, 50.26, "country.poland")]
    [InlineData("Bromberg", 18.00, 53.12, "country.poland")]
    [InlineData("Wilna", 25.28, 54.69, "country.poland")]
    [InlineData("Lemberg", 24.03, 49.84, "country.poland")]
    [InlineData("Danzig", 18.65, 54.35, "country.danzig")]
    [InlineData("Minsk", 27.56, 53.90, "country.soviet-union")]
    [InlineData("Wyborg", 28.75, 60.71, "country.finland")]
    [InlineData("Straßburg", 7.75, 48.57, "country.france")]
    [InlineData("Belfast", -5.93, 54.60, "country.united-kingdom")]
    [InlineData("Czernowitz", 25.94, 48.29, "country.romania")]
    [InlineData("Triest", 13.80, 45.66, "country.italy")]
    [InlineData("Algier", 3.05, 36.70, "country.france")]
    [InlineData("Delhi", 77.21, 28.61, "country.united-kingdom")]
    [InlineData("Seoul", 126.99, 37.55, "country.japan")]
    [InlineData("Harbin", 126.64, 45.75, "country.manchukuo")]
    [InlineData("Manila", 121.00, 14.60, "country.united-states")]
    [InlineData("Detroit", -83.10, 42.35, "country.united-states")]
    [InlineData("Seattle", -122.30, 47.60, "country.united-states")]
    [InlineData("Juneau", -134.42, 58.35, "country.united-states")]
    [InlineData("Toronto", -79.40, 43.70, "country.canada")]
    [InlineData("Tijuana", -117.00, 32.45, "country.mexico")]
    public void Cities_belong_to_their_owner_of_1933(string city, double longitude, double latitude, string owner)
    {
        var session = Start();

        var province = session.FindProvince(At(longitude, latitude));

        Assert.True(province is not null, $"{city} lies in no province.");
        Assert.Equal(owner, session.GetProvince(province.Value).Owner.Value);
    }

    [Fact]
    public void Every_country_owns_its_capital()
    {
        var session = Start();

        Assert.Equal(78, session.Countries.Count(country => !session.IsColony(country.Id)));
        Assert.All(session.Countries.Where(country => !session.IsColony(country.Id)), country =>
        {
            // Coastlines are simplified, so a harbour city may end up a few kilometres offshore.
            var province = Nearby(country.Capital).Select(session.FindProvince).FirstOrDefault(found => found is not null);
            Assert.True(province is not null, $"{country.Capital.Name} lies in no province.");
            Assert.Equal(country.Id, session.GetProvince(province.Value).Owner);
        });
    }

    [Fact]
    public void Countries_of_the_first_prototype_are_playable()
    {
        var playable = Start().Countries.Where(country => country.Playable).Select(country => country.Id.Value);

        Assert.Equal(
            ["country.france", "country.germany", "country.poland", "country.soviet-union", "country.united-kingdom"],
            playable);
    }

    [Fact]
    public void Neighbouring_provinces_share_their_borders()
    {
        var session = Start();

        // Germany and Poland must touch. With gaps or shifted points every edge would count as coast.
        var map = new BorderMap(session.Geometries.Where(
            geometry => session.GetProvince(geometry.Province).Owner.Value is "country.germany" or "country.poland"));
        var borders = map.GetAll(id => session.GetProvince(id).Owner);

        Assert.True(borders.Count(border => border.Kind == BorderKind.Country) > 100);
        Assert.True(borders.Count(border => border.Kind == BorderKind.Province) > 500);
    }

    [Fact]
    public void Every_playable_country_has_divisions_that_can_march()
    {
        var session = Start();
        foreach (var country in session.Countries.Where(country => country.Playable))
        {
            var game = session.StartNew(country.Id, Seed);
            var own = game.Divisions.Where(division => division.Owner == country.Id).ToArray();
            Assert.NotEmpty(own);
            Assert.Contains(own, division => game.Geometries.Any(geometry =>
                geometry.Province != division.Location
                && game.Execute(new MoveDivision(country.Id, division.Id, geometry.Province)) == CommandResult.Accepted));
        }
    }

    [Fact]
    public void Game_begins_shortly_after_the_seizure_of_power_and_the_Saar_returns_in_1935()
    {
        var germany = new CountryId("country.germany");
        var game = Start().StartNew(germany, Seed);
        Assert.Equal("1933-02-01 00:00", game.CurrentTime.ToString());
        var saar = game.FindProvince(At(7.00, 49.24))!.Value;
        game.Clock.SetPaused(false);
        game.Clock.SetSpeed(GameClock.SpeedCount);
        while (game.CurrentTime < GameTime.FromDateTime(new DateTime(1935, 3, 2, 0, 0, 0, DateTimeKind.Utc)))
        {
            game.Update(TimeSpan.FromSeconds(0.2));
        }

        Assert.Equal(germany, game.GetProvince(saar).Owner);
        var events = game.TakeEvents();
        var transfer = Assert.Single(events.OfType<ProvinceTransferred>());
        Assert.Equal((new CountryId("country.saar"), "1935-03-01"), (transfer.From, transfer.Time.ToString()[..10]));
        Assert.Empty(events.OfType<WarDeclared>());
    }

    [Fact]
    public void The_world_still_works_in_the_year_2200()
    {
        var session = Start();
        var start = session.StartNew(new CountryId("country.germany"), Seed).CreateSnapshot();
        var game = session.Continue(start with { Time = GameTime.FromDateTime(new DateTime(2200, 1, 1)) });
        game.Clock.SetPaused(false);
        game.Clock.SetSpeed(GameClock.SpeedCount);
        while (game.CurrentTime < GameTime.FromDateTime(new DateTime(2200, 1, 10)))
        {
            game.Update(TimeSpan.FromSeconds(0.2));
        }

        Assert.True(game.GetCountry(game.Player).Economy.DailyOutput > 0);
    }

    [Fact]
    public void The_technology_tree_reaches_from_1933_to_2200()
    {
        var session = Start();
        var technologies = session.Technologies;

        Assert.Equal(2200, technologies[^1].Year);
        foreach (var branch in Enum.GetValues<ResearchBranch>())
        {
            // No branch pauses for more than a generation.
            int[] years = [1933, .. technologies.Where(technology => technology.Branch == branch && technology.Year > 1933).Select(technology => technology.Year), 2200];
            Assert.All(years.Zip(years.Skip(1)), gap => Assert.InRange(gap.Second - gap.First, 0, 40));
        }

        Assert.All(session.Countries.Where(country => country.Playable), country =>
        {
            var research = session.StartNew(country.Id, Seed).Research;
            Assert.Contains(research.Technologies, technology => technology.IsKnown);
            Assert.DoesNotContain(research.Technologies, technology => technology.IsKnown && technology.Year > 1933);

            // Every playable country has something that nobody else can build.
            Assert.True(technologies.Count(technology => technology.IsNational && technology.Origins.Any(origin => origin.Country == country.Id)) >= 4);
        });
    }

    [Fact]
    public void Countries_develop_on_their_own_and_a_saved_game_keeps_it()
    {
        var germany = new CountryId("country.germany");
        var game = Start().StartNew(germany, Seed);
        var before = game.Research.Technologies.Count(technology => technology.IsKnown);
        game.Clock.SetPaused(false);
        game.Clock.SetSpeed(GameClock.SpeedCount);
        while (game.CurrentTime < GameTime.FromDateTime(new DateTime(1936, 1, 1)))
        {
            game.Update(TimeSpan.FromSeconds(0.2));
        }

        Assert.True(game.Research.Technologies.Count(technology => technology.IsKnown) > before);
        Assert.True(game.TakeEvents().OfType<TechnologyLearned>().Select(learned => learned.Country).Distinct().Count() > 10);
        var store = new SqliteSaveGameStore(_directory.File("saves"), NullLogger<SqliteSaveGameStore>.Instance);
        store.Save("Forschung", game.CreateSnapshot(), TestContext.Current.CancellationToken);
        var loaded = Start().Continue(store.Load("Forschung", TestContext.Current.CancellationToken));
        Assert.Equivalent(game.Research, loaded.Research, strict: true);
    }

    [Fact]
    public void Attacking_Poland_in_1939_brings_its_guarantors_into_the_war()
    {
        var poland = new CountryId("country.poland");
        var germany = new CountryId("country.germany");
        var game = Start().StartNew(poland, Seed);
        game.Clock.SetPaused(false);
        game.Clock.SetSpeed(GameClock.SpeedCount);
        while (game.CurrentTime < GameTime.FromDateTime(new DateTime(1939, 9, 3, 0, 0, 0, DateTimeKind.Utc)))
        {
            game.Update(TimeSpan.FromSeconds(0.2));
        }

        var events = game.TakeEvents();
        var attack = events.OfType<WarDeclared>().Single(war => war.Defender == poland);
        Assert.Equal((germany, 1939, 9), (attack.Attacker, attack.Time.ToDateTime().Year, attack.Time.ToDateTime().Month));
        Assert.Equal(
            ["country.france", "country.united-kingdom"],
            events.OfType<WarJoined>().Where(joined => joined.Supported == poland).Select(joined => joined.Country.Value));
        Assert.Contains(game.GetCountry(poland).Treaties, treaty =>
            treaty.Kind == TreatyKind.Alliance && treaty.Second.Value == "country.united-kingdom");
    }

    [Fact]
    public void Great_Britain_lets_India_go_and_the_player_can_make_Kenya_a_dependent_state()
    {
        var (britain, india, kenya) = (new CountryId("country.united-kingdom"), new CountryId("country.india"), new CountryId("country.kenya"));
        var session = Start();
        Assert.True(session.IsColony(india));
        Assert.Equal(britain, session.Dependencies.Single(dependency => dependency.Subject.Value == "country.egypt").Overlord);

        var start = session.StartNew(new CountryId("country.soviet-union"), Seed).CreateSnapshot();
        var game = session.Continue(start with
        {
            Time = GameTime.FromDateTime(new DateTime(1946, 12, 1)),
            Research = [],
            Unrest = [new Unrest(india, 895)],
        });
        game.Clock.SetPaused(false);
        game.Clock.SetSpeed(GameClock.SpeedCount);
        while (game.CurrentTime < GameTime.FromDateTime(new DateTime(1947, 3, 1)))
        {
            game.Update(TimeSpan.FromSeconds(0.2));
        }

        Assert.Contains(game.TakeEvents(), happened => happened is CountryFounded { Country.Value: "country.india", IsReleased: true });
        Assert.False(game.IsColony(india));
        Assert.True(game.GetCountry(india).Economy.Population > 250_000);

        var own = session.StartNew(britain, Seed);
        Assert.Equal(CommandResult.Accepted, own.CheckDependency(new ReleaseCountry(britain, kenya, true)));
        Assert.Equal(CommandResult.Accepted, own.Execute(new ReleaseCountry(britain, kenya, true)));
        Assert.Contains(own.Dependencies, dependency => dependency.Subject == kenya && dependency.Overlord == britain);
    }

    [Fact]
    public void After_the_war_years_powers_become_rivals_and_an_occupied_country_returns()
    {
        var (poland, germany) = (new CountryId("country.poland"), new CountryId("country.germany"));
        var session = Start();
        var start = session.StartNew(new CountryId("country.france"), Seed).CreateSnapshot();
        var game = session.Continue(start with
        {
            Time = GameTime.FromDateTime(new DateTime(1946, 1, 1)),
            Owners = [.. start.Owners.Select(owner => owner.Country == poland ? new ProvinceOwner(owner.Province, germany) : owner)],
            Divisions = [.. start.Divisions.Where(division => division.Owner != poland)],
            Treaties = [],
            Dependencies = [],
            Research = [],
            Unrest = [new Unrest(poland, Unrest.Full - 1)],
        });
        game.Clock.SetPaused(false);
        game.Clock.SetSpeed(GameClock.SpeedCount);
        while (game.CurrentTime < GameTime.FromDateTime(new DateTime(1946, 2, 15)))
        {
            game.Update(TimeSpan.FromSeconds(0.2));
        }

        Assert.Contains(game.TakeEvents(), happened => happened is CountryRestored { Country.Value: "country.poland" });
        Assert.Equal("country.united-states", game.GetRival(new CountryId("country.soviet-union"))?.Value);
        Assert.Contains(RelationReasonKind.Conquered, game.GetRelation(poland, germany).Reasons.Select(reason => reason.Kind));
        Assert.True(game.GetCountry(poland).DivisionCount > 0);
    }

    [Theory]
    [InlineData("New York", -73.90, 40.75, "New York")]
    [InlineData("Los Angeles", -118.20, 34.05, "Kalifornien")]
    [InlineData("Chicago", -87.75, 41.85, "Illinois")]
    [InlineData("Washington", -77.03, 38.91, "Maryland und Delaware")]
    [InlineData("Miami", -80.30, 25.80, "Florida")]
    [InlineData("Honolulu", -157.85, 21.35, "Hawaii")]
    public void The_United_States_consist_of_their_states(string city, double longitude, double latitude, string name)
    {
        var session = Start();

        var province = session.FindProvince(At(longitude, latitude));

        Assert.True(province is not null, $"{city} lies in no province.");
        Assert.Equal(name, session.GetProvince(province.Value).Definition.Name);
    }

    [Theory]
    [InlineData("Berlin", 13.40, 52.52, "Großstadt", GroundCondition.Dry)]
    [InlineData("Innsbruck", 11.40, 47.26, "Gebirge", GroundCondition.Snow)]
    [InlineData("Bastnach", 5.72, 50.00, "Wald", GroundCondition.Dry)]
    [InlineData("Pinsk", 26.10, 52.11, "Sumpf", GroundCondition.Snow)]
    [InlineData("Moskau", 37.62, 55.75, "Flachland", GroundCondition.Snow)]
    [InlineData("Lhasa", 91.13, 29.65, "Gebirge", GroundCondition.Snow)]
    [InlineData("Kairo", 31.24, 30.04, "Wüste", GroundCondition.Dry)]
    [InlineData("Leopoldville", 15.31, -4.33, "Dschungel", GroundCondition.Dry)]
    public void Land_and_weather_fit_well_known_places_in_February(string city, double longitude, double latitude, string terrain, GroundCondition ground)
    {
        var session = Start();

        var province = session.FindProvince(At(longitude, latitude));

        Assert.True(province is not null, $"{city} lies in no province.");
        var info = session.GetProvince(province.Value);
        Assert.Equal((terrain, ground), (info.Terrain?.Name, info.Ground));
    }

    [Fact]
    public void The_world_starts_in_the_Great_Depression_and_slowly_leaves_it()
    {
        var game = Start();
        CountryComparison[] Ill() => [.. game.CompareCountries().Where(country => country.CrisisLoss > 0)];
        var america = game.GetCountry(new("country.united-states")).Economy.Finance!;
        Assert.Equal((30, true), (america.LostPercent, america.State.Debt > 0));
        Assert.Equal(0, game.GetCountry(new("country.soviet-union")).Economy.Finance!.LostPercent);
        Assert.Equal(57, Ill().Length);

        game.Clock.SetPaused(false);
        game.Clock.SetSpeed(GameClock.SpeedCount);
        while (game.CurrentTime < GameTime.FromDateTime(new DateTime(1934, 2, 5)))
        {
            game.Update(TimeSpan.FromSeconds(0.2));
        }

        Assert.InRange(Ill().Length, 10, 50);
        Assert.InRange(game.GetCountry(new("country.united-states")).Economy.Finance!.LostPercent, 5, 25);
    }

    [Fact]
    public void Germany_loses_its_elections_in_1933_and_France_keeps_them()
    {
        var game = Start();
        PoliticsInfo Of(string country) => game.GetCountry(new(country)).Politics!;
        Assert.All(game.CompareCountries(), country => Assert.InRange(country.Satisfaction ?? 0, 10, 90));
        Assert.Equal(GovernmentForm.Democracy, Of("country.germany").State.Form);
        Assert.Equal(GovernmentForm.Dictatorship, Of("country.soviet-union").State.Form);
        Assert.All(game.CompareCountries(), country => Assert.Equal(1000, game.GetCountry(country.Country).Politics!.Parties.Sum(party => party.Permille)));

        game.Clock.SetPaused(false);
        game.Clock.SetSpeed(GameClock.SpeedCount);
        while (game.CurrentTime < GameTime.FromDateTime(new DateTime(1933, 6, 1)))
        {
            game.Update(TimeSpan.FromSeconds(0.2));
        }

        Assert.Equal(GovernmentForm.Dictatorship, Of("country.germany").State.Form);
        Assert.Equal(GovernmentForm.Democracy, Of("country.france").State.Form);
    }

    [Fact]
    public void The_Rhine_separates_Alsace_from_Baden_and_fortifications_stand_there()
    {
        var session = Start();
        var alsace = session.GetProvince(session.FindProvince(At(7.75, 48.57))!.Value);
        var baden = session.FindProvince(At(8.40, 49.00))!.Value;

        Assert.Contains(baden, alsace.Rivers);
        Assert.True(alsace.Fortification > 0);
        Assert.All(session.Geometries, geometry => Assert.NotNull(session.GetProvince(geometry.Province).Terrain));
    }

    [Fact]
    public void A_saved_game_continues_exactly_like_the_original()
    {
        var germany = new CountryId("country.germany");
        var game = Start().StartNew(germany, Seed);
        var munich = game.FindProvince(At(11.58, 48.14))!.Value;
        foreach (var division in game.Divisions.Where(division => division.Owner == germany).ToArray())
        {
            game.Execute(new MoveDivision(germany, division.Id, munich));
        }

        game.Clock.SetPaused(false);
        game.Clock.SetSpeed(GameClock.SpeedCount);
        Run(game, 60);
        var store = new SqliteSaveGameStore(_directory.File("saves"), NullLogger<SqliteSaveGameStore>.Instance);
        store.Save("Probe", game.CreateSnapshot(), TestContext.Current.CancellationToken);
        var loaded = Start().Continue(store.Load("Probe", TestContext.Current.CancellationToken));
        loaded.Clock.SetPaused(false);
        loaded.Clock.SetSpeed(GameClock.SpeedCount);
        game.TakeEvents();

        Run(game, 500);
        Run(loaded, 500);

        Assert.NotEqual(GameTime.Start, game.CurrentTime);
        Assert.Contains(game.Divisions, division => division.Location == munich && division.Name.StartsWith("4.", StringComparison.Ordinal));
        Assert.Equivalent(game.CreateSnapshot(), loaded.CreateSnapshot(), strict: true);
        Assert.Equal(game.TakeEvents(), loaded.TakeEvents());

        static void Run(GameSession session, int hours)
        {
            for (var passed = 0; passed < hours;)
            {
                passed += session.Update(TimeSpan.FromSeconds(0.05));
            }
        }
    }

    private static IEnumerable<GeoPoint> Nearby(CapitalDefinition capital) =>
        from ring in new[] { 0, 0.05, 0.1 }
        from step in Enumerable.Range(0, ring == 0 ? 1 : 8)
        select At(
            capital.Longitude + (ring * Math.Cos(step * Math.PI / 4)),
            capital.Latitude + (ring * Math.Sin(step * Math.PI / 4)));

    private static GeoPoint At(double longitude, double latitude) =>
        new((int)(longitude * GeoPoint.UnitsPerDegree), (int)(latitude * GeoPoint.UnitsPerDegree));

    private GameSession Start([CallerFilePath] string thisFile = "")
    {
        var path = _directory.File("game.db");
        using var scenario = File.OpenRead(Path.Combine(
            Path.GetDirectoryName(thisFile)!, "..", "..", "src", "WorldDominion.Client", "scenarios", "world-1933.json"));
        return new GameBootstrapper(
            new SqliteDatabaseInitializer(path, NullLogger<SqliteDatabaseInitializer>.Instance),
            new SqliteWorldDataStore(path, NullLogger<SqliteWorldDataStore>.Instance),
            NullLogger<GameBootstrapper>.Instance).Start(scenario, TestContext.Current.CancellationToken);
    }
}
