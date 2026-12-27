using System.Globalization;
using Godot;
using WorldDominion.Contracts;

namespace WorldDominion.Client.Ui;

/// <summary>German texts and small controls that several panels share.</summary>
internal static class Texts
{
    /// <summary>The game runs with invariant globalization, so the German separators are set here.</summary>
    public static readonly CultureInfo Numbers = CreateNumberFormat();

    /// <summary>Strength or organisation as a number from 0 to 100.</summary>
    public static int Percent(int condition) => condition * 100 / DivisionCondition.Full;

    /// <summary>Work is counted in thousandths of a factory day.</summary>
    public static string Work(long thousandths) => (thousandths / 1000.0).ToString("N1", Numbers);

    /// <summary>Why a command was refused.</summary>
    public static string Refusal(CommandResult result) => result switch
    {
        CommandResult.NotYourDivision => "Diese Division gehört dir nicht.",
        CommandResult.NoAccess => "Deine Truppen dürfen diese Provinz nicht betreten. Dafür müsstest du dem Land den Krieg erklären.",
        CommandResult.NoPath => "Dorthin führt kein Weg über Land.",
        CommandResult.Retreating => "Diese Division zieht sich zurück und nimmt keine Befehle an.",
        CommandResult.QueueFull => "Die Warteschlange ist voll.",
        CommandResult.AlreadyAtWar => "Ihr seid schon im Krieg.",
        _ => "Der Befehl ist nicht möglich.",
    };

    /// <summary>Adds a button that never takes the keyboard focus, so that the space bar keeps working as pause key.</summary>
    public static Button AddButton(Container parent, string text, Action pressed, string tooltip = "")
    {
        var button = new Button { Text = text, TooltipText = tooltip, FocusMode = Control.FocusModeEnum.None };
        button.Pressed += pressed;
        parent.AddChild(button);
        return button;
    }

    private static CultureInfo CreateNumberFormat()
    {
        var culture = (CultureInfo)CultureInfo.InvariantCulture.Clone();
        culture.NumberFormat.NumberGroupSeparator = ".";
        culture.NumberFormat.NumberDecimalSeparator = ",";
        return culture;
    }
}
