using System.Security.Cryptography;
using System.Text.Json;
using FO3.Domain.Cards;

namespace FO3.Domain.Clubs;

/// <summary>A card a manager owns. Two cards of one player can be in one club, so each has its own id.</summary>
public sealed class Card
{
    public required string Id { get; init; }
    public required int Spid { get; init; }
    /// <summary>+0 to +10. A club's first players are +0: no market value, not for sale.</summary>
    public int Grade { get; set; }
    /// <summary>In the second team; the squad is picked from the first.</summary>
    public bool SecondTeam { get; set; }
    public int Level { get; set; } = 1;
    public int Exp { get; set; }
    public int Jersey { get; set; }
    public string JerseyName { get; set; } = "";
    /// <summary>What else the save says about it, sent to the game as it is.</summary>
    public Dictionary<string, JsonElement> Details { get; set; } = [];

    /// <summary>An id as the game expects them: 24 hex digits.</summary>
    public static string NewId() => RandomNumberGenerator.GetHexString(24, lowercase: true);

    public int Rating(CardCatalog cards) => cards.Rating(Spid) + Grades.Boost(Grade);
    public long Price(CardCatalog cards) => Grades.Price(cards.Rating(Spid), Grade);
}
