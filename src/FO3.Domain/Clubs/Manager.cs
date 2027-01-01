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

    /// <summary>
    /// Puts the squad the client sent on the team sheet; what it leaves out stays. One that does not
    /// name eleven of this club's cards (the client can hold cards that are gone) changes nothing.
    /// </summary>
    /// <param name="preset">The squad A, B or C picked; the one left keeps its own.</param>
    public bool Arrange(Squad sheet, int? preset)
    {
        var positions = (from p in sheet.Positions
                         where p.Pos <= Domain.Cards.Positions.Sub && Card(p.Id) is not null
                         select new SquadPosition { Id = p.Id, Spid = Card(p.Id)!.Spid, Pos = p.Pos, Starting = p.Starting }).ToList();
        if (positions.Count(p => Domain.Cards.Positions.IsStarter(p.Pos)) != Squad.Starters)
            return false;
        if (preset is >= 0 and < Club.PresetSquads and var picked && picked != Club.PresetIdx)
        {
            Club.Presets = [.. Enumerable.Range(0, Club.PresetSquads).Select(i => i == Club.PresetIdx ? Club.Squad.Copy() : Club.Presets?.ElementAtOrDefault(i))];
            Club.PresetIdx = picked;
        }
        var squad = Club.Squad;
        squad.Positions = positions;
        squad.Formation = sheet.Formation ?? squad.Formation;
        squad.WorkRate = sheet.WorkRate ?? squad.WorkRate;
        if (Card(sheet.Captain) is not null)
            squad.Captain = sheet.Captain;
        // an empty place stays one: each has its own set piece
        if (sheet.Kickers.Count > 0 && sheet.Kickers.All(k => k == "" || Card(k) is not null))
            squad.Kickers = [.. sheet.Kickers.Take(Squad.KickerCount)];
        return true;
    }

    /// <summary>Team > Roles: the captain (<paramref name="kicker"/> null) or who takes a set piece.</summary>
    public bool GiveRole(int? kicker, string cardId)
    {
        if (Card(cardId) is null)
            return false;
        if (kicker is { } piece)
            Club.Squad.Kickers = [.. Enumerable.Range(0, Squad.KickerCount).Select(i => i == piece ? cardId : Club.Squad.Kickers.ElementAtOrDefault(i) ?? "")];
        else
            Club.Squad.Captain = cardId;
        return true;
    }

    /// <summary>Moves a card between the first and the second team. Returns why not, as the client names it.</summary>
    public string? Move(string cardId, bool toSecondTeam)
    {
        if (Card(cardId) is not { } card || toSecondTeam && Club.Squad.Has(cardId))
            return "TRANSFERMARKET_SELL_ERROR_FIRSTTEAM";
        if (!toSecondTeam && card.SecondTeam && Cards.Count(c => !c.SecondTeam) >= PlayerLimit)
            return "FIRSTTEAM_REGISTRATION_FAIL_POPUP_TITLE"; // it is full
        card.SecondTeam = toSecondTeam;
        return null;
    }

    /// <summary>Each level the manager reaches puts its reward in the bag and on the list the game shows after the match.</summary>
    /// <param name="rewards">What reaching a level gives.</param>
    public LevelGain GainExp(int exp, Func<int, IReadOnlyList<ItemCount>> rewards, DateTimeOffset now)
    {
        var before = (Level: Levels.Manager.Shown(Level), Exp);
        (Level, Exp) = Levels.Manager.Gain(before.Level, before.Exp, exp);
        for (var level = before.Level + 1; level <= Level; level++)
        {
            var items = rewards(level);
            (Details.Bag ??= []).Add(new()
            {
                Id = Clubs.Card.NewId(), Title = $"Hadiah naik level Lv.{level}", Msg = $"Level manajer naik ke {level}.", Items = [.. items], CreatedAt = now.ToUnixTimeSeconds(),
            });
            (Details.LevelReward ??= []).AddRange(items);
        }
        return new(exp, before, (Level, Exp));
    }

    /// <summary>A finished match in Manager > Info.</summary>
    /// <param name="kind">"league" or "cup".</param>
    public void Count(string kind, int goals, int conceded)
    {
        var record = Details.RecordOf(kind);
        record.Increase(goals > conceded ? "wins" : goals < conceded ? "losses" : "draws", 1);
        record.Increase("goals", goals);
        record.Increase("goalsconceded", conceded);
        record["streak"] = goals > conceded ? record.Number("streak") + 1 : 0;
        record.AtLeast("maxstreak", record.Number("streak"));
    }

    /// <summary>A match played to its end: studies go on and the staff at work used up one of its contract's.</summary>
    public void AfterMatch()
    {
        Club.StaffsMc++;
        foreach (var staff in Club.Staffs.Where(s => s.Status == "appointed"))
            staff.Life = Math.Max(0, staff.Life - 1);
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
    /// <summary>Item > Bag: rewards not taken yet.</summary>
    public List<BagEntry>? Bag { get; set; }
    /// <summary>What the last levels gave, until the game has shown it.</summary>
    public List<ItemCount>? LevelReward { get; set; }
    /// <summary>What phase B does not use yet, kept as it came.</summary>
    [JsonExtensionData] public Dictionary<string, JsonElement>? Rest { get; set; }

    /// <summary>The results of one kind of match, to add to.</summary>
    public JsonObject RecordOf(string kind)
    {
        Record ??= [];
        if (Record[kind] is not JsonObject record)
            Record[kind] = record = [];
        return record;
    }
}

public sealed record ItemCount(int ItemId, long Count)
{
    /// <summary>The item that is EP.</summary>
    public const int Ep = 1;
}

/// <summary>A reward waiting in Item > Bag.</summary>
public sealed class BagEntry
{
    [JsonPropertyName("_id")] public required string Id { get; init; }
    public string Title { get; set; } = "";
    public string Msg { get; set; } = "";
    public List<ItemCount> Items { get; set; } = [];
    public JsonArray Players { get; set; } = [];
    public long CreatedAt { get; set; }
    [JsonExtensionData] public Dictionary<string, JsonElement>? Rest { get; set; }
}

/// <summary>Counting in a record of the save: what is not there yet is 0.</summary>
public static class Counting
{
    public static int Number(this JsonObject record, string key) => (int?)record[key] ?? 0;
    public static void Increase(this JsonObject record, string key, int n) => record[key] = record.Number(key) + n;
    public static void AtLeast(this JsonObject record, string key, int n) => record[key] = Math.Max(record.Number(key), n);
}
