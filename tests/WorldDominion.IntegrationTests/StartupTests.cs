using Microsoft.Extensions.Logging.Abstractions;
using WorldDominion.Application;
using WorldDominion.Contracts;
using WorldDominion.Infrastructure.Persistence;

namespace WorldDominion.IntegrationTests;

public sealed class StartupTests : IDisposable
{
    private readonly TempDirectory _directory = new();

    public void Dispose() => _directory.Dispose();

    [Fact]
    public void Game_starts_on_a_new_and_on_an_existing_database()
    {
        var first = Start();
        var second = Start();

        Assert.Equal(new StartupReport(Migration.LoadEmbedded().Count, GameTime.Start), first);
        Assert.Equal(first, second);
    }

    private StartupReport Start() => new GameBootstrapper(
        new SqliteDatabaseInitializer(_directory.File("game.db"), NullLogger<SqliteDatabaseInitializer>.Instance),
        NullLogger<GameBootstrapper>.Instance).Start(TestContext.Current.CancellationToken);
}
