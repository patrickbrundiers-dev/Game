using Godot;
using WorldDominion.Contracts;

namespace WorldDominion.Client.Ui;

/// <summary>A flag in a golden frame.</summary>
internal sealed partial class FlagPicture : CenterContainer
{
    private readonly TextureRect _picture;
    private CountryId? _shown;

    public FlagPicture(Vector2 size)
    {
        MouseFilter = MouseFilterEnum.Ignore;
        _picture = new TextureRect
        {
            CustomMinimumSize = size,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.Scale,
            TextureFilter = TextureFilterEnum.LinearWithMipmaps,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        _picture.Draw += () => _picture.DrawRect(new Rect2(-1, -1, size + new Vector2(2, 2)), new Color("a8976a"), false, 2);
        AddChild(_picture);
    }

    /// <summary>Loads the flag of a country unless it is already there.</summary>
    public void Show(CountryDefinition country)
    {
        if (_shown != country.Id)
        {
            _shown = country.Id;
            _picture.Texture = Flags.Load(country);
        }
    }
}
