namespace FO3.Domain.Cards;

/// <summary>A card of the client's own database: read only, the same for everybody.</summary>
public sealed record CardInfo
{
    /// <summary>season * 1,000,000 + player id.</summary>
    public required int Spid { get; init; }
    public required int PlayerId { get; init; }
    public required int ClubId { get; init; }
    public required int NationalTeamId { get; init; }
    public required int LeagueId { get; init; }
    public required int Nationality { get; init; }
    public required int Position { get; init; }
    public required int OverallRating { get; init; }
    public required int Height { get; init; }
    public required int BirthYear { get; init; }
    public required int SkillMoves { get; init; }
    public required int Reputation { get; init; }
    public required int AttackingWorkRate { get; init; }
    public required int DefensiveWorkRate { get; init; }
    public required bool Licensed { get; init; }
    public required bool Transferable { get; init; }
    public required string JerseyName { get; init; }
    /// <summary>By <see cref="Stat"/>.</summary>
    public required IReadOnlyList<short> Stats { get; init; }

    public int Season => Spid / 1_000_000;
    public int this[Stat stat] => Stats[(int)stat];

    /// <summary>The rating the client shows for the card at a position (Enums.calcPosOvr).</summary>
    public int RatingAt(int position)
    {
        var sum = 0;
        foreach (var (stat, weight) in Positions.Weights(position))
            sum += weight * this[stat];
        return sum / 100;
    }

    /// <summary>The rating the client shows for the card: the one at its first position.</summary>
    public int Rating => _rating ??= RatingAt(Position);
    private int? _rating;
}
