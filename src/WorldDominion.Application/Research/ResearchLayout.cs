using WorldDominion.Contracts;

namespace WorldDominion.Application.Research;

/// <summary>Where a technology stands in the picture of the tree.</summary>
/// <param name="Technology">The technology.</param>
/// <param name="Column">Counted from the left. Later technologies never stand further left.</param>
/// <param name="Row">Counted from the top. Every branch has rows of its own.</param>
public readonly record struct ResearchPlace(TechnologyDefinition Technology, int Column, int Row);

/// <summary>The rows of a branch.</summary>
/// <param name="Branch">The branch, or null for the national technologies. Tactics of a country stand with all other tactics.</param>
/// <param name="FirstRow">Its first row.</param>
/// <param name="RowCount">How many rows it needs.</param>
public readonly record struct ResearchBand(ResearchBranch? Branch, int FirstRow, int RowCount);

/// <summary>The technologies that stand below each other.</summary>
/// <param name="FirstYear">The year of the oldest one.</param>
/// <param name="LastYear">The year of the newest one.</param>
public readonly record struct ResearchColumn(int FirstYear, int LastYear);

/// <summary>Arranges the technology tree: branches from top to bottom, time from left to right. National technologies come first, then tactics.</summary>
public sealed class ResearchLayout
{
    /// <summary>Most rows of a branch.</summary>
    private const int RowsPerBranch = 2;

    /// <summary>Arranges a tree.</summary>
    /// <param name="technologies">The technologies, sorted by year. Whatever one requires comes before it.</param>
    public ResearchLayout(IReadOnlyList<TechnologyDefinition> technologies)
    {
        ArgumentNullException.ThrowIfNull(technologies);
        var places = new Dictionary<TechnologyId, ResearchPlace>();
        var taken = new HashSet<(int Column, int Row)>();
        var columns = new List<ResearchColumn>();
        foreach (var technology in technologies)
        {
            // A new column begins as soon as the current one has no room or contains something that is required.
            var column = Math.Max(0, columns.Count - 1);
            var row = technology.Requires.Any(required => places[required].Column == column) ? null : FindRow(technology, column);
            if (row is null)
            {
                column++;
                row = FindRow(technology, column);
            }

            if (column >= columns.Count)
            {
                columns.Add(new ResearchColumn(technology.Year, technology.Year));
            }

            columns[column] = columns[column] with { LastYear = technology.Year };

            taken.Add((column, row!.Value));
            places.Add(technology.Id, new ResearchPlace(technology, column, row.Value));
        }

        // Rows that nothing stands in are left out.
        int[] rows = [.. taken.Select(place => place.Row).Distinct().Order()];
        Places = [.. technologies.Select(technology => places[technology.Id])
            .Select(place => place with { Row = Array.IndexOf(rows, place.Row) })];
        Columns = columns;
        Bands = [.. rows.Select((row, i) => (Branch: BranchOf(row / RowsPerBranch), Row: i)).GroupBy(entry => entry.Branch)
            .Select(band => new ResearchBand(band.Key, band.Min(entry => entry.Row), band.Count()))];

        // Next to a requirement of the same branch, the line between them stays straight.
        int? FindRow(TechnologyDefinition technology, int column)
        {
            var top = BandOf(technology) * RowsPerBranch;
            var favourite = technology.Requires.Select(required => places[required])
                .Where(place => BandOf(place.Technology) == BandOf(technology))
                .OrderByDescending(place => place.Column).Select(place => (int?)place.Row).FirstOrDefault() ?? top;
            return Enumerable.Range(top, RowsPerBranch).OrderBy(row => row == favourite ? 0 : 1).ThenBy(row => row)
                .Where(row => !taken.Contains((column, row))).Select(row => (int?)row).FirstOrDefault();
        }
    }

    /// <summary>Whether two technologies stand in the same band.</summary>
    public static bool AreTogether(TechnologyDefinition first, TechnologyDefinition second) => BandOf(first) == BandOf(second);

    /// <summary>Tactics stand above the other branches, although they are the last one.</summary>
    private static int BandOf(TechnologyDefinition technology) =>
        technology.Branch == ResearchBranch.Tactics ? 1 : technology.IsNational ? 0 : (int)technology.Branch + 2;

    private static ResearchBranch? BranchOf(int band) => band switch
    {
        0 => null,
        1 => ResearchBranch.Tactics,
        _ => (ResearchBranch)(band - 2),
    };

    /// <summary>All technologies with their places, in the order of the scenario.</summary>
    public IReadOnlyList<ResearchPlace> Places { get; }

    /// <summary>All columns from left to right.</summary>
    public IReadOnlyList<ResearchColumn> Columns { get; }

    /// <summary>All branches from top to bottom.</summary>
    public IReadOnlyList<ResearchBand> Bands { get; }
}
