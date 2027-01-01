using FO3.Domain.Cards;
using FO3.Domain.Clubs;

namespace FO3.Domain;

/// <summary>What the client's own files say, and what follows from it. Read only, the same for everybody.</summary>
public sealed class GameData(CardCatalog cards, Formations formations, Stadiums stadiums)
{
    public CardCatalog Cards { get; } = cards;
    public TeamColors Colors { get; } = new(cards);
    public Formations Formations { get; } = formations;
    public Stadiums Stadiums { get; } = stadiums;
    public Rosters Rosters { get; } = new(cards);
    public Leagues Leagues { get; } = new(cards);
}
