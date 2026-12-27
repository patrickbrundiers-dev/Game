using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace WorldDominion.Infrastructure.Persistence;

/// <summary>One numbered schema change. A released migration must never be edited.</summary>
/// <param name="Version">Position in the sequence, starting at 1.</param>
/// <param name="Name">File name without extension, for example <c>0001_initial</c>.</param>
/// <param name="Sql">The statements to run.</param>
public sealed record Migration(int Version, string Name, string Sql)
{
    /// <summary>SHA-256 of the SQL with normalized line endings, used to detect edited migrations.</summary>
    public string Checksum => Convert.ToHexStringLower(
        SHA256.HashData(Encoding.UTF8.GetBytes(Sql.ReplaceLineEndings("\n"))));

    /// <summary>Migrations of the game database, ordered by version.</summary>
    public static IReadOnlyList<Migration> LoadEmbedded() => LoadEmbedded("Migrations/");

    /// <summary>Migrations of saved games, ordered by version.</summary>
    public static IReadOnlyList<Migration> LoadEmbeddedForSaves() => LoadEmbedded("SaveMigrations/");

    private static IReadOnlyList<Migration> LoadEmbedded(string prefix)
    {
        var assembly = typeof(Migration).Assembly;
        return [.. assembly.GetManifestResourceNames()
            .Where(resource => resource.StartsWith(prefix, StringComparison.Ordinal))
            .Select(resource =>
            {
                using var stream = assembly.GetManifestResourceStream(resource)
                    ?? throw new InvalidOperationException($"Embedded migration '{resource}' is missing.");
                using var reader = new StreamReader(stream);
                var name = Path.GetFileNameWithoutExtension(resource[prefix.Length..]);
                var version = int.Parse(name.Split('_')[0], CultureInfo.InvariantCulture);
                return new Migration(version, name, reader.ReadToEnd());
            })
            .OrderBy(migration => migration.Version)];
    }
}
