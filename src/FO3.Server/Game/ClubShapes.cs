using FO3.Domain;
using FO3.Domain.Cards;
using FO3.Domain.Clubs;

namespace FO3.Server.Game;

/// <summary>Clubs, cards and staff as the client reads them: in /coach/me, in a match and where a team is shown.</summary>
internal static class ClubShapes
{
    /// <summary>A date as the game's W3C parser takes it.</summary>
    public static string W3c(DateTimeOffset t) => t.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss'.000Z'");

    public static object Level(Levels levels, int level, int exp)
    {
        level = levels.Shown(level);
        return new { level, exp = level >= levels.Top ? 0 : exp, to = levels.Need(level) };
    }

    /// <summary>Kit ids go to the engine as they are: team * 32 + 0 home, 1 away, 2 goalkeeper.</summary>
    public static int KitId(int teamId, int type) => teamId << 5 | type;

    public static object Kit(int teamId) => new
    {
        availables = new { home = new { id = KitId(teamId, 0) }, away = new { id = KitId(teamId, 1) }, goalie = new { id = KitId(teamId, 2) } },
    };

    public static object Stadium(GameData data, int id) => data.Stadiums.All.GetValueOrDefault(id) is { } s
        ? new { id, name = s.Name, yearbuilt = s.YearBuilt, capacity = s.Capacity }
        : new { id, name = "-", yearbuilt = "-", capacity = "-" };

    /// <summary>A player's club for the lobby, the team screens and a match.</summary>
    public static object Summary(GameData data, Team team, bool withBoosts = true) => data.Rosters.Find(team.TeamId)?.Info is { } info
        ? new { id = team.TeamId, name = info.Name, league = new { id = info.LeagueId }, nation = Nation(info), rival = new { name = info.Rival }, ovr = team.LineRatings(withBoosts) }
        : new { id = team.TeamId, ovr = team.LineRatings(withBoosts) };

    /// <summary>A real team nobody manages yet.</summary>
    public static object Summary(Roster roster) => new
    {
        teamid = roster.Info.TeamId, id = roster.Info.TeamId, numofselectableplayers = Rosters.MinPlayers, name = roster.Info.Name,
        league = new { id = roster.Info.LeagueId }, nation = Nation(roster.Info), rival = new { name = roster.Info.Rival },
        ovr = roster.LineRatings, teamgrade = roster.Stars,
    };

    private static object Nation(TeamInfo info) => new { id = info.NationId, name = info.NationName };

    /// <summary>
    /// A club with its cards. The squad refers to cards by id, and the client looks them up by _id in
    /// one screen and by id in another: a card has both.
    /// </summary>
    public static Dictionary<string, object?> Team(GameData data, Team team) => new()
    {
        ["teamid"] = team.TeamId,
        ["squad"] = team.Squad,
        ["captain"] = team.Squad.Captain,
        ["kickers"] = team.Squad.Kickers,
        ["presetidx"] = 0,
        ["players"] = team.Cards.Select(c => Card(data.Cards, c, team.IsFirstTeam(c))).ToList(),
        ["formations"] = Array.Empty<object>(),
        ["teamcolors"] = team.Colors.Select(Color).ToList(),
        ["staffs"] = Array.Empty<object>(),
        ["staffroles"] = Array.Empty<object>(),
        ["staffroleidx"] = 1,
        ["maxstaff"] = 0,
        ["staffsmc"] = 0,
    };

    /// <summary>The same for the player's own club: with its staff, the formations to pick from and the preset in use.</summary>
    public static Dictionary<string, object?> Team(GameData data, Team team, Manager manager)
    {
        var club = manager.Club;
        var shape = Team(data, team);
        shape["presetidx"] = club.PresetIdx;
        shape["formations"] = data.Formations.Of(team.TeamId);
        shape["staffs"] = club.Staffs.Select(Staff).ToList();
        shape["staffroles"] = Domain.Clubs.Staff.Frames.Select((_, i) => new Dictionary<string, object?>
        {
            ["roleidx"] = 1, ["slotidx"] = i + 1, ["open"] = true, ["staffid"] = club.StaffSlots.ElementAtOrDefault(i),
        }).ToList();
        shape["maxstaff"] = club.StaffMax ?? Domain.Clubs.Staff.DefaultLimit;
        shape["staffsmc"] = club.StaffsMc;
        return shape;
    }

    /// <param name="firstTeam">Only these can be put on the team sheet: no state means the second team.</param>
    public static Dictionary<string, object?> Card(CardCatalog cards, Card card, bool firstTeam)
    {
        // contract matches left and condition: always full, unless the save says otherwise
        var shape = new Dictionary<string, object?> { ["life"] = 100, ["stamina"] = 1 };
        foreach (var (name, value) in card.Details)
            shape[name] = value;
        shape["_id"] = shape["id"] = card.Id;
        shape["spid"] = card.Spid;
        shape["expandme"] = "player";
        shape["grade"] = card.Grade;
        shape["jersey"] = card.Jersey;
        shape["jerseyname"] = card.JerseyName;
        shape["levelinfo"] = Level(Levels.Player, card.Level, card.Exp);
        shape["price"] = card.Price(cards);
        if (firstTeam)
            shape["state"] = "first";
        return shape;
    }

    private static object Color(ActiveColor c) => new { teamcolorid = c.Color.Id, boostindex = c.Tier, teamid = TeamIdOf(c.Color, c.TeamId) };

    /// <summary>
    /// A special color's teamid is a text: the engine reads it as one when it checks the colors again at
    /// half time, and a number there crashed every second half.
    /// </summary>
    public static object TeamIdOf(TeamColor color, int teamId) => color.Type == TeamColorType.Special ? teamId.ToString() : teamId;

    /// <summary>Never an "id": the client names a staff only without one.</summary>
    public static Dictionary<string, object?> Staff(Staff s)
    {
        var shape = new Dictionary<string, object?>
        {
            ["_id"] = s.Id, ["stfid"] = s.StfId, ["commonname"] = $"STAFF_NAME_{s.StfId}", ["position"] = s.Position, ["grade"] = s.Grade,
            ["exp"] = s.Exp, ["gradeupto"] = s.GradeUpTo, ["life"] = s.Life, ["status"] = s.Status, ["material"] = s.IsMaterial, ["effect"] = s.Effect,
        };
        if (s.Rest?.TryGetValue("study", out var study) is true)
            shape["study"] = study;
        return shape;
    }
}
