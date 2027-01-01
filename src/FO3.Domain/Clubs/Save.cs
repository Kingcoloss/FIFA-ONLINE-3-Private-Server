using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using FO3.Domain.Matches;

namespace FO3.Domain.Clubs;

/// <summary>Everything one account has.</summary>
public sealed class Save
{
    /// <summary>The manager the player signed on with last; "" when there is none.</summary>
    public string CurrentManagerId { get; set; } = "";
    public List<Manager> Managers { get; set; } = [];
    public SaveDetails Details { get; set; } = new();

    /// <summary>The manager playing now: the one signed on, else (he was deleted) the other one.</summary>
    public Manager? Current => Managers.Find(m => m.Id == CurrentManagerId) ?? Managers.FirstOrDefault();

    public Manager? InSlot(int slot) => Managers.Find(m => m.Slot == slot);

    /// <summary>A new manager, in the place of the one in the slot, with the players chosen before (<see cref="SaveDetails.NewClub"/>) or all of the team's.</summary>
    public Manager Appoint(GameData data, int slot, string name, Roster roster, DateTimeOffset now)
    {
        var teamId = roster.Info.TeamId;
        var chosen = Details.NewClub is { } club && club.Slot == slot && club.TeamId == teamId ? club : null;
        Details.NewClub = null;
        var manager = new Manager
        {
            Id = Card.NewId(),
            Slot = slot,
            Name = name,
            TeamId = teamId,
            AppointedAt = now,
            Cards = [.. (chosen?.Players(roster) ?? roster.Cards).Select(c => c.ToCard())],
            Club = new() { Squad = NewSquad(data, roster, chosen) },
        };
        if (InSlot(slot) is { } old)
            Managers.Remove(old);
        Managers.Insert(Managers.Count(m => m.Slot < slot), manager);
        return manager;
    }

    /// <summary>The team's eleven without the players not chosen, in the club's own formation.</summary>
    public static Squad NewSquad(GameData data, Roster roster, NewClub? chosen)
    {
        var squad = roster.Squad.Copy();
        squad.Positions.RemoveAll(p => chosen is not null && !chosen.Spids.Contains(p.Spid));
        squad.Formation = data.Formations.Of(roster.Info.TeamId).FirstOrDefault()?.FormationId ?? squad.Formation;
        return squad;
    }

    /// <summary>
    /// Drops the managers whose restore time is over, with their clubs. What belongs to the account
    /// but to one club (league, cups, the last match, ...) goes with the manager signed on.
    /// </summary>
    public void RemoveDeletedManagers(DateTimeOffset now)
    {
        foreach (var gone in Managers.Where(m => m.DeletedAt <= now).ToList())
        {
            Managers.Remove(gone);
            if (gone.Id != CurrentManagerId)
                continue;
            CurrentManagerId = "";
            Details.Match = null;
            Details.League2 = null;
            foreach (var key in (string[])["cups", "trade", "club", "worldcup"])
                Details.Rest?.Remove(key);
        }
    }
}

/// <summary>The parts of the save that are the account's.</summary>
public sealed class SaveDetails
{
    /// <summary>The game's options as the client saved them.</summary>
    public Dictionary<string, JsonObject> Option { get; set; } = [];
    /// <summary>The last key preset of each device (0 keyboard, 1 gamepad).</summary>
    [JsonPropertyName("controlType")] public Dictionary<string, int> ControlType { get; set; } = [];
    /// <summary>The match played last, as the game got it.</summary>
    public JsonObject? Match { get; set; }
    /// <summary>The stadium, time, weather, length and ball picked last.</summary>
    public JsonObject? MatchPrefs { get; set; }
    /// <summary>Single > League.</summary>
    public Season? League2 { get; set; }
    /// <summary>The players picked for a manager about to be made.</summary>
    public NewClub? NewClub { get; set; }
    /// <summary>What phase B does not use yet, kept as it came.</summary>
    [JsonExtensionData] public Dictionary<string, JsonElement>? Rest { get; set; }
}

/// <param name="Spids">The players picked of the team's.</param>
public sealed record NewClub(int Slot, int TeamId, IReadOnlyList<int> Spids)
{
    public IEnumerable<RosterCard> Players(Roster roster) => roster.Cards.Where(c => Spids.Contains(c.Info.Spid));
}
