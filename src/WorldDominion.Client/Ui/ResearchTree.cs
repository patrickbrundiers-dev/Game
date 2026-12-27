using Godot;
using WorldDominion.Application.Research;
using WorldDominion.Contracts;

namespace WorldDominion.Client.Ui;

/// <summary>Draws the technology tree. It knows what a country has reached, but it changes nothing.</summary>
internal sealed partial class ResearchTree : Control
{
    private const float ColumnWidth = 206;
    private const float RowHeight = 45;
    private const float HeaderHeight = 28;
    private const float LabelWidth = 128;
    private const float BranchGap = 5;
    private static readonly Vector2 NodeSize = new(176, 39);

    private static readonly Color Ink = new("f4f0e2");
    private static readonly Color Locked = new("8d897b");
    private static readonly Color Line = new(0.6f, 0.58f, 0.5f, 0.5f);
    private static readonly Color Gold = new("e8b84a");
    private static readonly Color Known = new("6fae55");
    private static readonly Color Active = new("58a6d6");

    private readonly Font _font = GD.Load<Font>("res://Art/fonts/BarlowCondensed-SemiBold.ttf");
    private readonly Dictionary<TechnologyId, Rect2> _boxes = [];
    private readonly HashSet<TechnologyId> _path = [];
    private Dictionary<TechnologyId, TechnologyInfo> _states = [];
    private Dictionary<TechnologyId, TechnologyDefinition> _technologies = [];
    private ResearchLayout? _layout;
    private CountryId? _country;
    private IReadOnlyList<TechnologyId> _queue = [];

    /// <summary>Raised when the player clicks on a technology.</summary>
    public event Action<TechnologyId>? Chosen;

    /// <summary>The technology whose requirements are shown.</summary>
    public TechnologyId? Selected { get; private set; }

    /// <summary>How far the view has been moved. The names of the branches stay in sight.</summary>
    public float Offset { get; set; }

    /// <summary>The same from top to bottom. The years stay in sight.</summary>
    public float TopOffset { get; set; }

    /// <summary>Shows the tree of a country and its state.</summary>
    public void Show(CountryId country, IReadOnlyList<TechnologyDefinition> all, ResearchInfo research)
    {
        _states = research.Technologies.ToDictionary(state => state.Id);
        if (_country != country)
        {
            _country = country;
            TechnologyDefinition[] technologies = [.. all.Where(technology => _states[technology.Id].IsAvailable)];
            _layout = new ResearchLayout(technologies);
            _technologies = technologies.ToDictionary(technology => technology.Id);
            _boxes.Clear();
            foreach (var (technology, column, row) in _layout.Places)
            {
                _boxes.Add(technology.Id, new Rect2(new Vector2(LabelWidth + (column * ColumnWidth), TopOf(row)), NodeSize));
            }

            var last = _layout.Bands[^1];
            CustomMinimumSize = new Vector2(
                LabelWidth + (_layout.Columns.Count * ColumnWidth), TopOf(last.FirstRow + last.RowCount - 1) + RowHeight);
        }

        _queue = research.Queue;
        QueueRedraw();
    }

    /// <summary>Marks a technology and everything that leads to it.</summary>
    public void Select(TechnologyId? technology)
    {
        Selected = technology;
        _path.Clear();
        if (technology is { } id)
        {
            Follow(id);
        }

        QueueRedraw();

        void Follow(TechnologyId step)
        {
            if (_path.Add(step))
            {
                foreach (var required in _technologies[step].Requires)
                {
                    Follow(required);
                }
            }
        }
    }

    /// <summary>The left edge of the first technology that is not known.</summary>
    public float FindFrontier() => _layout?.Places.Where(place => !_states[place.Technology.Id].IsKnown)
        .Select(place => _boxes[place.Technology.Id].Position.X).DefaultIfEmpty(CustomMinimumSize.X).Min() ?? 0;

    /// <summary>Where a technology stands.</summary>
    public Rect2 GetBox(TechnologyId technology) => _boxes[technology];

    public override void _GuiInput(InputEvent @event)
    {
        if (@event is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } click)
        {
            foreach (var (id, box) in _boxes)
            {
                if (box.HasPoint(click.Position))
                {
                    AcceptEvent();
                    Chosen?.Invoke(id);
                    return;
                }
            }
        }
    }

    public override void _Draw()
    {
        if (_layout is null)
        {
            return;
        }

        DrawBranches();
        foreach (var (technology, _, _) in _layout.Places)
        {
            foreach (var required in technology.Requires)
            {
                // Lines between branches would hide the tree, so they appear only for the selected technology.
                var isOnPath = _path.Contains(technology.Id) && _path.Contains(required);
                if (isOnPath || ResearchLayout.AreTogether(_technologies[required], technology))
                {
                    DrawLink(_boxes[required], _boxes[technology.Id], isOnPath ? Gold : Line, isOnPath ? 2.5f : 1.5f);
                }
            }
        }

        foreach (var (technology, _, _) in _layout.Places)
        {
            DrawNode(technology, _states[technology.Id], _boxes[technology.Id]);
        }

        DrawLabels();
        DrawYears();
    }

    private void DrawYears()
    {
        DrawRect(new Rect2(Offset, TopOffset, Size.X - Offset, HeaderHeight - 2), new Color("15191b"));
        for (var column = 0; column < _layout!.Columns.Count; column++)
        {
            // A column that has left the view on the left would cover the names of the branches.
            var x = LabelWidth + (column * ColumnWidth);
            if (x >= Offset + LabelWidth - 14)
            {
                var (first, latest) = _layout.Columns[column];
                DrawString(
                    _font, new Vector2(x, TopOffset + 20), first == latest ? $"{first}" : $"{first} bis {latest}", HorizontalAlignment.Center, NodeSize.X, 17, Gold);
            }
        }
    }

    private float TopOf(int row) =>
        HeaderHeight + (row * RowHeight) + (_layout!.Bands.Count(band => band.FirstRow <= row) * BranchGap);

    private void DrawBranches()
    {
        foreach (var band in _layout!.Bands)
        {
            DrawRect(BoxOf(band), band.Branch is { } branch ? new Color(1, 1, 1, (int)branch % 2 == 0 ? 0.045f : 0.02f) : Gold with { A = 0.08f });
        }
    }

    private void DrawLabels()
    {
        DrawRect(new Rect2(Offset, 0, LabelWidth - 14, Size.Y), new Color("15191b"));
        foreach (var branch in _layout!.Bands)
        {
            var band = BoxOf(branch);
            DrawRect(new Rect2(Offset, band.Position.Y, 4, band.Size.Y), Gold with { A = 0.7f });
            DrawString(
                _font, new Vector2(Offset + 12, band.GetCenter().Y + 6), branch.Branch is { } id ? Texts.Branch(id) : "Landeseigen", HorizontalAlignment.Left, LabelWidth - 28, 17, Ink);
        }
    }

    private Rect2 BoxOf(ResearchBand band) => new(0, TopOf(band.FirstRow) - 4, Size.X, band.RowCount * RowHeight);

    private void DrawLink(Rect2 from, Rect2 to, Color color, float width)
    {
        var start = new Vector2(from.End.X, from.GetCenter().Y);
        var end = new Vector2(to.Position.X, to.GetCenter().Y);
        var bend = end.X - 14;
        DrawPolyline([start, new Vector2(bend, start.Y), new Vector2(bend, end.Y), end], color, width);
    }

    private void DrawNode(TechnologyDefinition technology, TechnologyInfo state, Rect2 box)
    {
        var place = IndexInQueue(technology.Id);
        var (frame, fill) = state.IsKnown ? (Known, new Color("24381f"))
            : place >= 0 ? (Active, new Color("1c3444"))
            : state.IsOpen ? (Gold, new Color("38311d"))
            : (Locked with { A = 0.6f }, new Color("202427"));
        DrawRect(box, fill);
        if (!state.IsKnown && state.ProgressPercent > 0)
        {
            DrawRect(new Rect2(box.Position, new Vector2(box.Size.X * state.ProgressPercent / 100, box.Size.Y)), Active with { A = 0.45f });
        }

        var isSelected = Selected == technology.Id;
        DrawRect(box, isSelected ? Ink : frame, false, isSelected ? 3 : 1.5f);
        var ink = state.IsKnown || state.IsOpen || place >= 0 ? Ink : Locked;
        var room = box.Size.X - 14;
        var size = 16;
        while (size > 12 && _font.GetStringSize(technology.Name, HorizontalAlignment.Left, -1, size).X > room)
        {
            size--;
        }

        DrawString(_font, box.Position + new Vector2(7, 17), technology.Name, HorizontalAlignment.Left, room, size, ink);
        var note = state.IsKnown ? "erforscht"
            : place == 0 ? $"in Arbeit, {state.ProgressPercent} %"
            : place > 0 ? $"Platz {place + 1} der Liste"
            : $"{state.Year}";
        DrawString(_font, box.Position + new Vector2(7, 33), note, HorizontalAlignment.Left, room, 13, state.IsKnown ? Known : frame with { A = 1 });
    }

    private int IndexInQueue(TechnologyId technology)
    {
        for (var i = 0; i < _queue.Count; i++)
        {
            if (_queue[i] == technology)
            {
                return i;
            }
        }

        return -1;
    }
}
