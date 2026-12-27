using Godot;

namespace WorldDominion.Client.Ui;

/// <summary>How a piece of news is marked.</summary>
internal enum NewsTone
{
    /// <summary>Neither good nor bad.</summary>
    Neutral,

    /// <summary>Good for the player, or peaceful.</summary>
    Good,

    /// <summary>Wars and losses.</summary>
    Bad,
}

/// <summary>The latest news as cards. Each one disappears after a while.</summary>
internal sealed partial class NewsFeed : VBoxContainer
{
    private const double Seconds = 8;
    private const int MostCards = 5;

    private readonly List<(Control Card, double SecondsLeft)> _cards = [];

    public override void _Ready()
    {
        Alignment = AlignmentMode.End;
        MouseFilter = MouseFilterEnum.Ignore;
        AddThemeConstantOverride("separation", 6);
    }

    /// <summary>Adds a card at the bottom.</summary>
    public void Add(string text, NewsTone tone)
    {
        var card = new PanelContainer { ThemeTypeVariation = "NewsPanel", MouseFilter = MouseFilterEnum.Ignore };
        var color = tone switch
        {
            NewsTone.Good => new Color("67a84d"),
            NewsTone.Bad => new Color("c8402a"),
            _ => new Color("d9a93c"),
        };
        card.Draw += () => card.DrawRect(new Rect2(0, 0, 4, card.Size.Y), color);
        card.AddChild(new Label { Text = text, AutowrapMode = TextServer.AutowrapMode.WordSmart });
        AddChild(card);
        _cards.Add((card, Seconds));
        if (_cards.Count > MostCards)
        {
            Remove(0);
        }
    }

    /// <summary>Removes all cards.</summary>
    public void Clear()
    {
        while (_cards.Count > 0)
        {
            Remove(0);
        }
    }

    public override void _Process(double delta)
    {
        for (var i = _cards.Count - 1; i >= 0; i--)
        {
            _cards[i] = _cards[i] with { SecondsLeft = _cards[i].SecondsLeft - delta };
            if (_cards[i].SecondsLeft <= 0)
            {
                Remove(i);
            }
        }
    }

    private void Remove(int index)
    {
        _cards[index].Card.QueueFree();
        _cards.RemoveAt(index);
    }
}
