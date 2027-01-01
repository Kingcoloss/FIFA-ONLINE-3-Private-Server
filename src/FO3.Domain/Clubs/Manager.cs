using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace FO3.Domain.Clubs;

/// <summary>A manager (the client says coach): an account has up to two, each with a club of its own.</summary>
public sealed class Manager
{
    public const int Slots = 2, StartingEp = 1_000_000, DefaultPlayerLimit = 200;
    /// <summary>How long a deleted manager can still be restored.</summary>
    public static readonly TimeSpan RestoreTime = TimeSpan.FromMinutes(5);

    public required string Id { get; init; }
    public required int Slot { get; init; }
    public required string Name { get; set; }
    /// <summary>The club's team in the client's database: its name, crest, kits and league.</summary>
    public required int TeamId { get; set; }
    public long Ep { get; set; } = StartingEp;
    public int Level { get; set; } = 1;
    public int Exp { get; set; }
    public required DateTimeOffset AppointedAt { get; set; }
    /// <summary>Deleted by the player, and gone for good at this time.</summary>
    public DateTimeOffset? DeletedAt { get; set; }

    public Club Club { get; set; } = new();
    /// <summary>In the order the game lists them.</summary>
    public List<Card> Cards { get; set; } = [];
    /// <summary>The tactics saved, by preset (0 to 5), as the client sent them.</summary>
    public Dictionary<string, JsonObject> Tactics { get; set; } = [];
    public ManagerDetails Details { get; set; } = new();

    public bool IsActive => DeletedAt is null;
    /// <summary>How many players, and how many of them in the first team, the club may hold.</summary>
    public int PlayerLimit => Math.Min(1000, DefaultPlayerLimit + (Details.ClubSlots ?? 0));
    public Card? Card(string id) => Cards.Find(c => c.Id == id);

    /// <summary>Moves the cheapest cards off the team sheet to the second team while the first has more than the club may hold.</summary>
    public void BalanceFirstTeam(GameData data)
    {
        var extra = Cards.Count(c => !c.SecondTeam || Club.Squad.Has(c.Id)) - PlayerLimit;
        foreach (var card in Cards.Where(c => !c.SecondTeam && !Club.Squad.Has(c.Id)).OrderBy(c => c.Price(data.Cards)).Take(Math.Max(0, extra)).ToList())
            card.SecondTeam = true;
    }
}

/// <summary>What a manager did and has, as the save keeps it.</summary>
public sealed class ManagerDetails
{
    /// <summary>Seconds.</summary>
    public long PlayTime { get; set; }
    public int? ClubSlots { get; set; }
    /// <summary>The Shop's second money.</summary>
    public long? Es { get; set; }
    /// <summary>Results by kind of match, and the Market's.</summary>
    public JsonObject? Record { get; set; }
    /// <summary>What phase B does not use yet, kept as it came.</summary>
    [JsonExtensionData] public Dictionary<string, JsonElement>? Rest { get; set; }
}
