using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using FO3.Domain;
using FO3.Domain.Clubs;
using FO3.Domain.Matches;

namespace FO3.Server.Game;

/// <summary>
/// The resource /match/&lt;id&gt; as the client reads it. Its handlers run inside a call of the engine:
/// what is missing here does not show an error, it ends the game.
/// </summary>
internal static class MatchShapes
{
    /// <summary>A match about to be played: me on the left, whoever is at home.</summary>
    /// <param name="type">The client's name for the kind of match. One that is not a single player's would look for another player's game.</param>
    public static JsonObject New(Turn t, string type, object mine, object theirs, MatchSettings settings, bool atHome, int difficulty, object? leagueParam = null)
    {
        var match = Node(new
        {
            id = $"{t.Now.ToUnixTimeSeconds():x8}{RandomNumberGenerator.GetHexString(16, lowercase: true)}",
            type,
            created = ClubShapes.W3c(t.Now),
            stage = "created",
            side = new { left = mine, right = theirs },
            elo = new { left = new { rating = 1000 }, right = new { rating = 1000 } },
            boostweekid = 0,
            gamesettings = new Dictionary<string, object>
            {
                ["home"] = atHome,
                ["simulated"] = false,
                ["canHaveReferee"] = false,
                // kinds of kit for left and right, not ids: an id there gives checkerboard shirts
                ["kit"] = (string[])(atHome ? ["home", "away"] : ["away", "home"]),
                ["stadium"] = settings.Stadium,
                ["tod"] = settings.TimeOfDay,
                ["weather"] = settings.Weather,
                ["halfLength"] = settings.HalfLength,
                ["ball"] = new { id = settings.Ball, availables = MatchSettings.Balls },
                ["stadiumchange"] = true,
                ["timechange"] = true,
                ["weatherchange"] = true,
                ["matchtimechange"] = true,
                ["difficulty"] = difficulty,
                // the rest is read by the engine; the values are its own defaults
                ["gameType"] = type,
                ["gameSpeed"] = 1,
                ["crowd"] = 100,
                ["pitchWear"] = 1,
                // three referees of its database: with one unknown it draws deformed ones
                ["refereeIdSelector"] = 112,
                ["subRefereeIds"] = (int[])[178, 157],
                ["cardstrictness"] = 0,
                ["foulstrictness"] = 0,
                ["disableMomentum"] = false,
                ["bookingsOn"] = true,
                ["offsidesOn"] = true,
                ["injuriesOn"] = true,
                ["foulsOn"] = true,
                ["fatigueOn"] = true,
                ["subOnBench"] = 5,
                ["availableSubs"] = 3,
                ["drawMode"] = 0,
                ["shootoutmode"] = false,
                ["prevScore"] = new { home = 0, away = 0 },
            },
            leagueparam = leagueParam,
        });
        // read before there are any
        match["result"] = match["reward"] = null;
        return match;
    }

    /// <summary>The manager's side, as his club is now.</summary>
    public static object Mine(GameData data, Manager m)
    {
        var team = Team.Of(data, m);
        var shape = Side(data, team);
        shape["presetidx"] = m.Club.PresetIdx;
        shape["formations"] = data.Formations.Of(m.TeamId);
        // the engine walks both lists with the length of one
        shape["staffroles"] = team.Working.Select((s, i) => new { roleidx = 1, slotidx = i + 1, open = true, staffid = s.Id }).ToList();
        shape["staffs"] = team.Working.Select(s => new Dictionary<string, object?>(ClubShapes.Staff(s))
        {
            ["stat"] = s.Effect.GroupBy(e => e.Effect).ToDictionary(e => e.Key, e => e.Sum(x => x.Amount)),
        }).ToList();
        // not ready: the client tells it is only when it is not yet
        return Side(shape, team, [new { id = m.Id, name = m.Name, levelinfo = ClubShapes.Level(Levels.Manager, m.Level, m.Exp) }], Tactics.Of(m), ready: false);
    }

    /// <summary>A real team that the game plays.</summary>
    public static object Opponent(GameData data, int teamId)
    {
        var team = Team.Of(data, teamId);
        var shape = Side(data, team);
        shape["formations"] = (Formation[])[Rosters.Standard];
        return Side(shape, team, [], [Tactics.Default(0)], ready: true);
    }

    private static object Side(Dictionary<string, object?> shape, Team team, object[] users, IEnumerable<JsonObject> tactics, bool ready) => new
    {
        team = shape, squad = team.Squad, players = users, tactics, ready, kit = ClubShapes.Kit(team.TeamId), club = new { clubname = "" },
    };

    private static Dictionary<string, object?> Side(GameData data, Team team)
    {
        var shape = ClubShapes.Team(data, team);
        // a player's first card here gives the season on his badge in the match: the ones in the squad go first
        shape["players"] = team.Cards.OrderBy(c => !team.Squad.Has(c.Id)).Select(c => new Dictionary<string, object?>(ClubShapes.Card(data.Cards, c, team.IsFirstTeam(c)))
        {
            ["rankedcards"] = null, // read as soon as it is missing
        }).ToList();
        // the list next to it shows the ratings without team color and staff, which only count in the match
        shape["summary"] = ClubShapes.Summary(data, team, withBoosts: false);
        shape["kit"] = ClubShapes.Kit(team.TeamId);
        return shape;
    }

    public static JsonObject Node(object shape) => JsonSerializer.SerializeToNode(shape, SaveJson.Options)!.AsObject();

    public static object Resource(JsonObject match) => new { uri = $"/match/{match["id"]}", body = match };

    public static object Gain(Levels levels, LevelGain gain, out object prev, out object current)
    {
        prev = ClubShapes.Level(levels, gain.Before.Level, gain.Before.Exp);
        current = ClubShapes.Level(levels, gain.After.Level, gain.After.Exp);
        return Amount(gain.Exp);
    }

    /// <summary>"extra" is a boost's part; clubs, which give them, come in phase C.</summary>
    public static object Amount(int n) => new { total = n, detail = new { @base = n, extra = 0 } };
}
