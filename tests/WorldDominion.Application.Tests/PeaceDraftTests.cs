using WorldDominion.Application;
using WorldDominion.Contracts;

namespace WorldDominion.Application.Tests;

public class PeaceDraftTests
{
    private readonly GameSession _session;
    private readonly PeaceDraft _draft;
    private readonly ProvinceId[] _blue;

    public PeaceDraftTests()
    {
        var start = new GameSession(1, TestWorld.Create()).StartNew(TestWorld.Red);
        var snapshot = start.CreateSnapshot();
        _blue = [.. snapshot.Owners.Where(owner => owner.Country == TestWorld.Blue).Select(owner => owner.Province).Order()];
        _session = start.Continue(snapshot with
        {
            Owners = [.. snapshot.Owners.Select(owner => new ProvinceOwner(owner.Province, TestWorld.Red))],
            Divisions = [.. snapshot.Divisions.Where(division => division.Owner == TestWorld.Red)],
            Conferences = [new(TestWorld.Blue, TestWorld.Red, new GameTime(300), [], _blue)],
        });
        _draft = new PeaceDraft(_session, _session.ConferencesOfPlayer.Single());
    }

    [Fact]
    public void Without_a_decision_the_player_keeps_everything()
    {
        Assert.Equal(CommandResult.Accepted, _draft.Check());
        Assert.False(_draft.LoserLivesOn);
        Assert.Equal(_blue.Length, _draft.Count(TestWorld.Red));
        Assert.Empty(_draft.Command.Awards);
        Assert.Equal([TestWorld.Blue], _draft.Recipients);
    }

    [Fact]
    public void Provinces_can_be_given_and_taken_back()
    {
        var capital = _session.GetCountry(TestWorld.Blue).Definition.CapitalProvince;

        Assert.True(_draft.Assign(capital, TestWorld.Blue));
        Assert.Equal((TestWorld.Blue, 1, true), (_draft.GetOwner(capital), _draft.Count(TestWorld.Blue), _draft.LoserLivesOn));
        Assert.Equal(CommandResult.Accepted, _draft.Check());

        Assert.True(_draft.Assign(capital, TestWorld.Red));
        Assert.Empty(_draft.Command.Awards);
        Assert.False(_draft.Assign(capital, new("country.x")));
        Assert.False(_draft.Assign(new("province.x"), TestWorld.Blue));
    }

    [Fact]
    public void Only_a_loser_that_lives_on_can_become_dependent()
    {
        _draft.AsSubject = true;
        Assert.False(_draft.Command.AsSubject);

        _draft.ReturnAll();
        Assert.True(_draft.Command.AsSubject);
        Assert.Equal(CommandResult.Accepted, _session.Execute(_draft.Command));
        Assert.Contains(_session.Dependencies, dependency => dependency.Subject == TestWorld.Blue && dependency.Overlord == TestWorld.Red);
    }

    [Fact]
    public void A_colony_shows_its_movement_until_it_is_free()
    {
        var session = new GameSession(1, TestWorld.CreateWithColony()).StartNew(TestWorld.Blue);
        var home = session.Geometries.Select(geometry => geometry.Province).Where(id => session.GetMovement(id) is not null).ToArray();
        Assert.Equal([session.GetCountry(TestWorld.Green).Definition.CapitalProvince], home);

        Assert.Equal(CommandResult.Accepted, session.Execute(new ReleaseCountry(TestWorld.Blue, TestWorld.Green, false)));
        Assert.Null(session.GetMovement(home[0]));
    }

    [Fact]
    public void Reparations_stay_within_their_limits_and_the_decision_can_be_carried_out()
    {
        _draft.ChangeReparations(-500);
        Assert.Equal(0, _draft.ReparationPercent);
        _draft.ChangeReparations(500);
        Assert.Equal(PeaceTerms.MostPercent, _draft.ReparationPercent);

        _draft.ReturnAll();
        Assert.Equal(_blue.Length, _draft.Count(TestWorld.Blue));
        Assert.Equal(CommandResult.Accepted, _session.Execute(_draft.Command));
        Assert.Empty(_session.ConferencesOfPlayer);
        Assert.Equal(_blue.Length, _session.GetCountry(TestWorld.Blue).ProvinceCount);
        Assert.Equal(_session.GetArmyLimit(TestWorld.Blue), 2);

        _draft.KeepAll();
        Assert.Equal(CommandResult.NoSuchConference, _draft.Check());
    }
}
