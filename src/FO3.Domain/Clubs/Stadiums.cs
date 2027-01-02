namespace FO3.Domain.Clubs;

public sealed record Stadium(string Name, int YearBuilt, int Capacity);

/// <param name="All">The stadiums of the client's database.</param>
/// <param name="Teams">A club's home stadium.</param>
/// <param name="Names">The names the client shows, in its language.</param>
public sealed record Stadiums(IReadOnlyDictionary<int, Stadium> All, IReadOnlyDictionary<int, int> Teams, IReadOnlyDictionary<int, string> Names)
{
    public static Stadiums None { get; } = new(new Dictionary<int, Stadium>(), new Dictionary<int, int>(), new Dictionary<int, string>());

    /// <summary>The lobby's: what a match uses when nobody picks one.</summary>
    public const int Default = 112;

    /// <summary>The ones with a model, day and night light and a crowd in the client: any other is a broken scene.</summary>
    public static IReadOnlyList<int> Playable { get; } =
    [
        1, 2, 5, 13, 14, 26, 28, 29, 30, 32, 33, 34, 35, 41, 100, 112, 113, 115, 116, 135, 137, 147, 149, 153, 156, 157, 158, 175,
        176, 178, 179, 180, 181, 182, 183, 192, 193, 194, 195, 196, 197, 212, 228, 229, 246, 247, 248, 249, 261, 262, 264, 265, 326,
        327, 329, 330, 331, 332, 333, 335, 336, 337, 341, 343, 344, 345, 347, 348, 349, 355,
    ];

    /// <summary>A club's home stadium; 0: none in the client's database.</summary>
    public int HomeOf(int teamId) => Teams.GetValueOrDefault(teamId);

    /// <summary>The client's name for it, else the database's without its "(old name)".</summary>
    public string NameOf(int id) => Names.GetValueOrDefault(id) ?? (All.GetValueOrDefault(id) is { } s
        ? (s.Name.EndsWith(')') && s.Name.IndexOf('(') is > 0 and var i ? s.Name[..i].TrimEnd() : s.Name) : $"Stadium {id}");
}
