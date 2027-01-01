namespace FO3.Domain.Clubs;

public sealed record PitchSpot(double X, double Y);

/// <summary>A formation of the client's own table: eleven positions and where they stand (0..1, y from the own goal).</summary>
public sealed record Formation(int FormationId, string FormationName, IReadOnlyList<int> Positions, IReadOnlyList<PitchSpot> Offsets);

/// <param name="Common">The ones every team can pick, by name.</param>
/// <param name="Teams">The own formation of a team.</param>
public sealed record Formations(IReadOnlyList<Formation> Common, IReadOnlyDictionary<int, Formation> Teams)
{
    public static Formations None { get; } = new([], new Dictionary<int, Formation>());

    /// <summary>What Team > Formation offers: the club's own first (else 4-4-2(1)), then the common ones.</summary>
    public IReadOnlyList<Formation> Of(int teamId)
    {
        var own = Teams.GetValueOrDefault(teamId) ?? Common.FirstOrDefault(f => f.FormationName == "4-4-2(1)");
        return own is null ? Common : [own, .. Common.Where(f => f.FormationId != own.FormationId)];
    }

    public Formation? Find(int? id) => Common.Concat(Teams.Values).FirstOrDefault(f => f.FormationId == id);
}
