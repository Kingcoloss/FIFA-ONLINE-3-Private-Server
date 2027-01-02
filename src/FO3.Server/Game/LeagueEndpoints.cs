using FO3.Domain;
using FO3.Domain.Cards;
using FO3.Domain.Clubs;
using FO3.Domain.Matches;

namespace FO3.Server.Game;

/// <summary>Single > League: starting a season, its rounds, its records and its end.</summary>
public static class LeagueEndpoints
{
    private const int StatisticLeaders = 3;
    private static readonly string[] Lines = ["GK", "DF", "MF", "FW"], Statistics = ["ratings", "goals", "assists", "tackles", "passes", "saves"];

    public static void MapLeague(this IEndpointRouteBuilder game, GameRules rules)
    {
        game.MapRead("/league2/me", t => t.Save.Current is { } m ? Body(t, m) : null);

        // the screen that starts a season: every level can be picked
        game.MapRead("/league2/reward", _ => Enumerable.Range(1, Season.TopLevel - Season.FirstLevel + 1).Select(i => new { ep = 20_000 * i, items = Array.Empty<object>() }));
        game.MapRead("/league2/sponsor/{level:int}", _ => new
        {
            result = true, level = 1, maxround = 2 * (Leagues.Size - 1) - 1,
            sponsors = Sponsors.All.Select(s => new { _id = s.SponsorId, sponsorid = s.SponsorId, missions = (object[])[new { mid = s.Mission }] }),
        });
        game.MapClub("/league2/calendar", (t, m) =>
        {
            var league = t.Data.Rosters.Find(m.TeamId)?.Info.LeagueId ?? 0;
            var level = Math.Clamp(t.Request.Int("difficulty") ?? Season.FirstLevel, Season.FirstLevel, Season.TopLevel);
            t.Save.Details.League2 = Season.Start(league, t.Data.Leagues.Opponents(league, m.TeamId), level, t.Request.Body["sponsor"]?.DeepClone(), t.Now);
            return Changed(t, m);
        });
        game.MapClub("/league2/abandon", (t, m) =>
        {
            t.Save.Details.League2 = new() { DifficultySelect = t.Save.Details.League2?.DifficultySelect ?? Season.FirstLevel };
            return Changed(t, m);
        });

        // a round: my match, or the day without one
        game.MapClub("/league2/match", (t, m) =>
        {
            if (Started(t) is not { } season || t.Request.Int("home") is not { } home || t.Request.Int("away") is not { } away
                || (home == m.TeamId) == (away == m.TeamId) || !season.League!.Teams.Contains(home) || !season.League.Teams.Contains(away))
                return Failed;
            var (round, manage) = (t.Request.Int("round") ?? 0, t.Request.Text("playtype") == "mgr");
            var match = MatchShapes.New(t, manage ? "League_2_league_MGR" : "League_2_league",
                MatchShapes.Mine(t.Data, m), MatchShapes.Opponent(t.Data, home == m.TeamId ? away : home),
                MatchSettings.Of(t.Save.Details.MatchPrefs ?? [], t.Data.Stadiums, home, t.Random), home == m.TeamId, season.DifficultySelect,
                new { matchtype = "league", round, home, away, leagueid = season.LeagueId });
            t.Save.Details.Match = match;
            season.Pending = new((string)match["id"]!, round, home, away);
            return new { result = true, resources = (object[])[MatchShapes.Resource(match)] };
        });
        // it costs a coupon, and items come with the Shop
        game.MapRead("/league2/match/sim", _ => new { result = false, reason = "NOT_ENOUGH_ITEM" });
        game.MapClub("/league2/sleep", (t, m) =>
        {
            if (Started(t) is not { } season)
                return Failed;
            var leagueparam = Play(t, m, season, t.Request.Int("round") ?? 0, null);
            return new { result = true, leagueparam, resources = (object[])[Resource(t, m)] };
        });
        game.MapRead("/league2/back", _ => new { result = true });

        game.MapRead("/league2/sponsor/achievement", t => new { result = true, level = 1, missions = (object[])[Mission(t)] });
        game.MapRead("/league2/history/players/league", t => t.Save.Details.League2?.PlayerRecords.Values ?? (IEnumerable<PlayerRecord>)[]);
        game.MapRead("/league2/leader/league", Leaders);
        // the league's own cup is never entered
        game.MapRead("/league2/history/players/cup", _ => Array.Empty<object>());
        game.MapRead("/league2/leader/cup", _ => Lines.Concat(Statistics).ToDictionary(k => k, _ => Array.Empty<object>()));

        game.MapClub("/league2/end", (t, m) => End(t, m, rules));
    }

    private static object Failed { get; } = new { result = false, reason = "LEAGUE_FAIL" };

    private static Season? Started(Turn t) => t.Save.Details.League2 is { League: not null, IsFinished: false } season ? season : null;

    /// <summary>Plays a round, in the shape the client adds to its calendar.</summary>
    /// <param name="mine">The manager's result; null when his team has no match.</param>
    public static object Play(Turn t, Manager m, Season season, int round, Goals? mine)
    {
        var before = season.League!.MatchRecords.Count;
        var matches = season.Play(round, m.TeamId, mine, id => (id == m.TeamId ? Team.Of(t.Data, m) : Team.Of(t.Data, id)).Strength, t.Random);
        if (season.League.MatchRecords.Count > before && matches.FirstOrDefault(r => r.Home == m.TeamId || r.Away == m.TeamId) is { } own)
        {
            var (goals, conceded) = own.Home == m.TeamId ? (own.Goals.Home, own.Goals.Away) : (own.Goals.Away, own.Goals.Home);
            m.Count("league", goals, conceded);
        }
        return new { matchtype = "league", round, leaguematches = matches };
    }

    private static object Changed(Turn t, Manager m) => new { result = true, resources = (object[])[Resource(t, m)] };
    public static object Resource(Turn t, Manager m) => new { uri = "/league2/me", body = Body(t, m) };

    private static object Body(Turn t, Manager m)
    {
        var season = t.Save.Details.League2 ?? new();
        return new
        {
            teamid = m.TeamId, leagueid = season.LeagueId ?? t.Data.Rosters.Find(m.TeamId)?.Info.LeagueId ?? 0,
            difficultybest = Season.TopLevel, difficultyselect = season.DifficultySelect, laststatus = season.LastStatus,
            // no cupqualifier or cupfinal: with one there the client builds cup groups out of nothing and stops
            cupinfo = new { entered = false }, leader = new { league = new { }, cup = new { } }, sponsoroffice = season.SponsorOffice,
            openingday = season.League is null ? null : season.OpeningDay, league = season.League,
        };
    }

    private static object Mission(Turn t)
    {
        var season = t.Save.Details.League2 ?? new();
        var (progress, achievement) = Sponsors.ProgressOf(season, t.Save.Current?.TeamId ?? 0);
        return new { mid = Sponsors.Of(season).Mission, achievement, progress = (int[])[progress] };
    }

    /// <summary>Best eleven, by the average rating of who played in each line, and the best of each statistic. The manager's players only.</summary>
    private static object? Leaders(Turn t)
    {
        if (t.Save.Current is not { } m)
            return null;
        var records = t.Save.Details.League2?.PlayerRecords.Values.Where(r => r.Matches > 0).ToList() ?? [];
        object Entry(PlayerRecord r, double value) => new { spid = r.Spid, teamid = m.TeamId, value };
        var leaders = Lines.ToDictionary(line => line, line =>
        {
            var places = m.Club.Squad.Eleven.Count(p => Positions.Line(p.Pos) == line.ToLowerInvariant());
            return records.Where(r => Positions.Line(r.Role) == line.ToLowerInvariant() && Positions.IsStarter(r.Role))
                .OrderByDescending(r => r.Average).Take(places).Select(r => Entry(r, r.Average)).ToList();
        });
        foreach (var statistic in Statistics)
        {
            double Value(PlayerRecord r) => statistic switch
            {
                "ratings" => r.Average, "goals" => r.Goals, "assists" => r.Assists, "tackles" => r.Tackles, "saves" => r.Saves,
                _ => r.PassTries == 0 ? 0 : PyMath.Round((double)r.Passes / r.PassTries, 2), // the share that arrived
            };
            leaders[statistic] = [.. records.Where(r => Value(r) != 0).OrderByDescending(Value).Take(StatisticLeaders).Select(r => Entry(r, Value(r)))];
        }
        return leaders;
    }

    private static object End(Turn t, Manager m, GameRules rules)
    {
        if (Started(t) is not { } season || !season.League!.Statistics.ContainsKey(m.TeamId))
            return Failed;
        var reward = SeasonReward.Give(season, m, Team.Of(t.Data, m), rules.League(season.DifficultySelect), rules.LevelReward, t.Now);
        MatchShapes.Gain(Levels.Manager, reward.Manager, out var prev, out var current);
        var total = reward.PlaceEp + reward.SponsorEp + reward.LeaderEp;
        return new
        {
            result = true,
            promotion = new { current = reward.Level, next = reward.NextLevel },
            rewards = new
            {
                coach = new { prev, current, reward = new { total = reward.Manager.Exp } },
                money = new { prev = reward.EpBefore, reward = new { total, detail = new { season = reward.PlaceEp, sponsor = reward.SponsorEp, leader = reward.LeaderEp } } },
            },
            sponsorRewards = new
            {
                sponsorid = season.Sponsor?.ToString(), level = 1, achievement = reward.Achieved,
                missions = (object[])[new { mid = Sponsors.Of(season).Mission, achievement = reward.Achieved, progress = (int[])[reward.Progress] }],
            },
            leaderRewards = reward.Leaders.ToDictionary(l => l.Key, l => l.Value.Select(x => new { spid = x.Spid, teamid = m.TeamId, value = x.Value, reward = new { count = x.Ep } })),
            seasonRewards = new { items = Array.Empty<object>() },
            resources = (object[])[Resource(t, m)],
        };
    }
}
