using Godot;
using WorldDominion.Contracts;

namespace WorldDominion.Client.Ui;

/// <summary>Finds the flag of a country.</summary>
internal static class Flags
{
    /// <summary>The picture named after the country, or its colour on the map if there is none.</summary>
    public static Texture2D Load(CountryDefinition country)
    {
        var path = $"res://Art/flags/{country.Id.Value[(country.Id.Value.LastIndexOf('.') + 1)..]}.png";
        if (ResourceLoader.Exists(path))
        {
            return GD.Load<Texture2D>(path);
        }

        var picture = Image.CreateEmpty(30, 20, false, Image.Format.Rgb8);
        picture.Fill(new Color((uint)((country.ColorRgb << 8) | 0xFF)));
        return ImageTexture.CreateFromImage(picture);
    }
}
