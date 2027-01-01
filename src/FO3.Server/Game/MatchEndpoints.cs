using System.Text.Json;
using System.Text.Json.Nodes;
using FO3.Domain.Clubs;
using FO3.Domain.Matches;

namespace FO3.Server.Game;

/// <summary>
/// A match from its squad screen to its result. The game plays it by itself; the server moves it from
/// stage to stage, each with a screen of the client: created, squad, setting, playing, closed.
/// </summary>
public static class MatchEndpoints
{
    public static void MapMatch(this IEndpointRouteBuilder game, GameRules rules)
    {
        // Training Ground, where the tutorial starts: nobody keeps its result
        game.MapRead("/match/campaign", t =>
        {
            if (t.Save.Current is not { } m)
                return null;
            var opponent = m.TeamId == 243 ? 241 : 243;
            var match = MatchShapes.New(t, "League_league", MatchShapes.Mine(t.Data, m), MatchShapes.Opponent(t.Data, opponent),
                new(Stadiums.Default, 0, 0, MatchSettings.HalfLengths[0], 0), atHome: true, difficulty: 0);
            return new { result = true, resources = (object[])[MatchShapes.Resource(match)] };
        });
        game.MapRead("/match/{id}", t => MatchOf(t) ?? []);
        game.MapStep("/match/{id}/player/ready", (t, match) =>
        {
            var stage = (string)match["stage"]!;
            if (t.Request.IsOn("ready") && (t.Request.Body["stage"]?.ToString() ?? stage) == stage)
                match["stage"] = stage switch { "created" => "squad", "squad" => "setting", _ => stage };
        });
        game.MapStep("/match/{id}/side/{side:regex(^(left|right)$)}/ready", (t, match) =>
        {
            match["side"]![t["side"]]!["ready"] = t.Request.IsOn("ready");
            if (t.Request.IsOn("ready"))
                match["stage"] = "playing";
        });
        game.MapStep("/match/{id}/gamesettings", ChangeSettings);

        // a change on the squad screen before the match is one of the club's, as in Team > Formation
        game.MapClub("/match/{id}/side/left/squad", (t, m) =>
        {
            if (MatchOf(t) is not { } match || !SquadEndpoints.Arrange(t, m))
                return new { result = false, reason = "PLAYERLIST_CHANGEPLAYER_FAIL_POPUP_INFO_UNUSABLEPLAYER" };
            var (old, side) = (match["side"]!["left"]!, MatchShapes.Node(MatchShapes.Mine(t.Data, m)));
            side["ready"] = old["ready"]!.DeepClone();
            match["side"]!["left"] = side;
            return new { result = true, resources = (object[])[MatchShapes.Resource(match), CoachMe.Resource(t)] };
        });

        // what happens on the pitch, as it happens: nobody needs it here
        game.MapRead("/match/{id}/gameplay/event/{n}", _ => new { result = true });
        game.MapClub("/match/{id}/end", (t, m) => End(t, m, rules));

        // the level-up window after the match; the rewards themselves are in the bag
        game.MapClub("/coach/me/level/reward", (_, m) =>
        {
            var got = m.Details.LevelReward ?? [];
            m.Details.LevelReward = null;
            return got.GroupBy(i => i.ItemId).Select(i => new { itemid = i.Key, count = i.Sum(x => x.Count), staticdata = rules.Item(i.Key) });
        });
    }

    /// <summary>A step of the match being played; the client goes on when the match comes back. Another match than that one is refused.</summary>
    private static void MapStep(this IEndpointRouteBuilder game, string path, Action<Turn, JsonObject> step) => game.MapChange(path, t =>
    {
        if (MatchOf(t) is not { } match)
            return null;
        step(t, match);
        return new { result = true, resources = (object[])[MatchShapes.Resource(match)] };
    });

    private static JsonObject? MatchOf(Turn t) => t.Save.Details.Match is { } match && (string?)match["id"] == t["id"] ? match : null;

    /// <summary>{kit, side} changes a side's kit; {stadium}, {tod}, {weather}, {halfLength} and {ball: {id}} are kept for the next matches too.</summary>
    private static void ChangeSettings(Turn t, JsonObject match)
    {
        var (settings, body) = (match["gamesettings"]!, t.Request.Body);
        var choices = t.Save.Details.MatchPrefs ??= [];
        if (t.Request.Text("kit") is "home" or "away" && t.Request.Int("side") is 0 or 1)
            settings["kit"]![t.Request.Int("side")!.Value] = t.Request.Text("kit");
        foreach (var (name, known) in ((string, IReadOnlyList<int>)[])
                 [("stadium", Stadiums.Playable), ("tod", MatchSettings.TimesOfDay), ("weather", MatchSettings.Weathers), ("halfLength", MatchSettings.HalfLengths)])
            if (int.TryParse(body[name]?.ToString(), out var value) && known.Contains(value))
                (settings[name], choices[name]) = (value, value);
        if (int.TryParse((body["ball"] as JsonObject)?["id"]?.ToString(), out var ball) && MatchSettings.Balls.Contains(ball))
            (settings["ball"]!["id"], choices["ball"]) = (ball, ball);
    }

    /// <summary>The game's report: it comes back as the match's result, with the reward. A report sent twice counts once.</summary>
    private static object End(Turn t, Manager m, GameRules rules)
    {
        if (MatchOf(t) is not { } match)
            return new { result = true }; // the Training Ground's
        var resources = new List<object> { MatchShapes.Resource(match) };
        if ((string?)match["stage"] == "closed")
            return new { result = true, resources };

        var stats = (JsonObject)t.Request.Body.DeepClone();
        stats.Remove("_method");
        var report = new MatchReport(stats);
        var (left, right) = (SideOf("left"), SideOf("right"));
        report.Complete(left.TeamId, left.Squad, right.TeamId, right.Squad);
        match["result"] = stats;
        match["reward"] = MatchShapes.Node(Reward(MatchReward.Give(m, report, rules.LevelReward, t.Random, t.Now), rules));
        match["stage"] = "closed";
        m.AfterMatch();

        var season = t.Save.Details.League2;
        object? leagueParam = null;
        if (season?.Pending is { } pending && pending.Id == t["id"])
        {
            var goals = new Goals(report.GoalsOf("home"), report.GoalsOf("away"));
            if (report.TeamOf("home") == pending.Away) // the report's home is the left side
                goals = new(goals.Away, goals.Home);
            leagueParam = LeagueEndpoints.Play(t, m, season, pending.Round, goals);
            season.Count(report.CardsOf(m));
            season.Pending = null;
            resources.Add(LeagueEndpoints.Resource(t, m));
        }
        return new { result = true, leagueparam = leagueParam, resources };

        (int TeamId, Squad Squad) SideOf(string side) =>
            ((int)match["side"]![side]!["team"]!["teamid"]!, match["side"]![side]!["squad"]!.Deserialize<Squad>(SaveJson.Options)!);
    }

    private static object Reward(MatchReward reward, GameRules rules)
    {
        var selected = new { normal = (int[])[0] };
        var manager = MatchShapes.Gain(Levels.Manager, reward.Manager, out var prev, out var current);
        return new
        {
            matchRewardBackType = 0,
            extra = new { selected, availables = reward.Cards.Select(ep => new { itemid = ItemCount.Ep, count = ep, staticdata = rules.Item(ItemCount.Ep) }) },
            selected,
            coach = new { reward = manager, prev, current },
            money = new { reward = MatchShapes.Amount(reward.Ep) },
            players = reward.Players.Select(p =>
            {
                var exp = MatchShapes.Gain(Levels.Player, p.Gain, out var before, out var after);
                return new { id = p.Card.Id, spid = p.Card.Spid, prev = before, current = after, reward = exp };
            }),
            missions = Array.Empty<object>(),
            exptankinfo = new { },
        };
    }
}
