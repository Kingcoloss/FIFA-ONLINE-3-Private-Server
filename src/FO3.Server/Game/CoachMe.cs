using System.Text.Json.Nodes;
using FO3.Domain;
using FO3.Domain.Clubs;

namespace FO3.Server.Game;

/// <summary>
/// The resource /coach/me: everything the client knows about the manager who plays. It is the
/// body of GET /coach/me and comes with every answer that changes the club.
/// </summary>
internal static class CoachMe
{
    /// <summary>The ladders the client has (Enums.LADDER_MATCH_COUNT and the 3 vs 3 of roles).</summary>
    public const int Ladders = 6;
    private const int StartRating = 1000;
    /// <summary>Everybody is a VIP member: Enums.VIP_DETAIL_VIP, until 2035.</summary>
    private const int Vip = 2;
    private const long VipUntil = 2_051_222_400_000;
    /// <summary>The ticket of the locker room, whose icon the client has.</summary>
    private const int LockerRoomTicket = 801;

    /// <summary>An answer that brings the manager's resource up to date in the client.</summary>
    public static object Changed(Turn t, params ReadOnlySpan<object> more) => new { result = true, resources = (object[])[Resource(t), .. more] };

    public static object Resource(Turn t) => new { uri = "/coach/me", body = Body(t, t.Save.Current!) };

    public static object Body(Turn t, Manager m)
    {
        var (data, club) = (t.Data, m.Club);
        var team = Team.Of(data, m);
        var appointed = ClubShapes.W3c(m.AppointedAt);
        var market = Part(m, "market");
        return new
        {
            id = m.Id, _id = m.Id, hiderank = false, name = m.Name, slot = m.Slot, teamid = m.TeamId,
            team = ClubShapes.Team(data, team, m),
            formations = data.Formations.Of(m.TeamId),
            teamsquadlist = new { preset = Presets(team, club) },
            // without a date in mpdata.until the client stops before it reads the players
            money = new { ep = m.Ep, es = m.Details.Es ?? 0, cash = 0, mp = 0, useable_mp = 0, mpdata = new { point = 0, until = "2030-01-01T00:00:00.000Z" } },
            igr = true, vipDetail = Vip, vipExpireAt = VipUntil, vipStatus = new Dictionary<string, long> { ["VIP1"] = VipUntil },
            sp = new { point = 0 }, gpdata = new { point = 0, until = ClubShapes.W3c(t.Now.AddDays(7)) }, badges = Array.Empty<int>(), currentbadge = 0,
            levelinfo = ClubShapes.Level(Levels.Manager, m.Level, m.Exp),
            createdat = appointed, playtime = m.Details.PlayTime,
            career = new
            {
                appat = appointed, clubs = 1, maxplayers = m.Cards.Count, buyplayers = Count(market, "buy"), sellplayers = Count(market, "sell"),
                maxbuy = market["maxbuy"], maxsell = market["maxsell"], // without them: "no trades"
            },
            statistics = Statistics(m, t.Now),
            profile = new { description = "", views = 0 },
            league = new { leagueid = data.Rosters.Find(m.TeamId)?.Info.LeagueId ?? 0 },
            club = new Dictionary<string, object?> { ["clubid"] = null }, uimode = 0,
            limits = new { cups = 3, players = m.PlayerLimit, baseplayers = Manager.DefaultPlayerLimit, firstTeam = m.PlayerLimit },
            playlimit = new { }, // it has to be there: League's buttons stay off without it
            kit = ClubShapes.Kit(m.TeamId), summary = ClubShapes.Summary(data, team), stadium = new { id = data.Stadiums.HomeOf(m.TeamId) },
            items = (object[])[LockerRoom],
            scouters = Scouts, transferfavorites = Array.Empty<int>(), currdivision = "", multiplay = Array.Empty<object>(), matchstats = Array.Empty<object>(), cups = Array.Empty<object>(),
        };
    }

    /// <summary>Squads A, B and C; the one in use is the squad itself, one never used starts as a copy of it.</summary>
    private static IEnumerable<Squad> Presets(Team team, Club club)
    {
        var firstTeam = team.Cards.Where(team.IsFirstTeam).Select(c => c.Id).ToHashSet();
        for (var i = 0; i < Club.PresetSquads; i++)
        {
            if (i == club.PresetIdx || club.Presets?.ElementAtOrDefault(i)?.Copy() is not { } squad)
                yield return team.Squad;
            else
            {
                squad.Positions.RemoveAll(p => !firstTeam.Contains(p.Id));
                yield return team.Complete(squad);
            }
        }
    }

    /// <summary>Manager > Info: it stops at the first part that is missing, so all of them are there.</summary>
    private static object Statistics(Manager m, DateTimeOffset now)
    {
        var (league, cup, friendly) = (Part(m, "league"), Part(m, "cup"), Part(m, "friendly"));
        return new
        {
            ladder = Ladder(now),
            league = new
            {
                wins = Count(league, "wins"), draws = Count(league, "draws"), losses = Count(league, "losses"),
                goals = Count(league, "goals"), goalsconceded = Count(league, "goalsconceded"),
                normalwins = Count(league, "normalwins"), noramlbest = Count(league, "noramlbest"), // the client's spelling
                ultimatewins = Count(league, "ultimatewins"), ultimatebest = Count(league, "ultimatebest"),
                winningstreak = new { max = Count(league, "maxstreak") }, leaguewins = (int[])[0],
            },
            friendly = new { custom = Row("custom"), quick = Row("quick"), vscom = Row("vscom") },
            simulation = new { custom = None(), quick = None(), vscom = None() },
            winstreak = Array.Empty<int>(), club = new { },
            // seasonid "" = not registered for the regional league
            esports2 = new
            {
                seasonid = "", introid = "", elo = StartRating, wins = 0, losses = 0, forfeits = 0, midwins = 0, midmatches = 0, rank = 0, rewarded = true, midrewarded = Array.Empty<int>(),
            },
            cup = new
            {
                wins = Count(cup, "wins"), draws = Count(cup, "draws"), losses = Count(cup, "losses"), abandonments = Count(cup, "abandonments"),
                cupwins = cup["cupwins"] ?? Zeros, highrecords = cup["best"],
            },
        };

        static object None() => new { wins = 0, draws = 0, losses = 0 };

        // 1 vs 1 to 5 vs 5
        object Row(string kind) => new
        {
            wins = friendly[kind]?["wins"] ?? Zeros, draws = friendly[kind]?["draws"] ?? Zeros, losses = friendly[kind]?["losses"] ?? Zeros,
            winningstreak = kind == "quick" ? new { max = (int[])[Count(friendly, "best")] } : null,
        };
    }

    /// <summary>Rank is off until phase C: this month's season, with no match played.</summary>
    private static object Ladder(DateTimeOffset now)
    {
        var unranked = Each(new { name = "DIVISION_AMATEUR_C", rank = 0 });
        return new
        {
            seasons = (object[])
            [
                new
                {
                    sid = now.UtcDateTime.ToString("yyyyMM"), elos = Each(Array.Empty<object>()), wins = Each(0), losses = Each(0), forfeits = Each(0), rank = Each(0),
                    recentmatches = Each(Array.Empty<object>()), swins = Each(0), slosses = Each(0), division = unranked, highrecord = Each(new { elo = StartRating, rank = 0 }),
                },
            ],
            highrecords = new { elo = Each(StartRating), division = unranked, count = 0, rank = Each(0), winningstreak = Each(0) },
        };
        static IEnumerable<T> Each<T>(T value) => Enumerable.Repeat(value, Ladders);
    }

    private static object LockerRoom { get; } = new
    {
        _id = "lockerroomticket", id = "lockerroomticket", itemid = LockerRoomTicket, remains = 1, count = 1, expireable = true, expired = false,
        createat = 1_483_228_800_000, expireat = VipUntil,
        staticdata = new
        {
            itemid = LockerRoomTicket, productid = LockerRoomTicket, name = "Tiket locker room", category = "LOCKERROOM", type = "LOCKERROOM", unit = "COUNT", itemicon = LockerRoomTicket,
        },
    };

    /// <summary>The scouts of Player > Trade: what each wants. At most five, or the client lights the wrong row.</summary>
    private static object[] Scouts { get; } =
    [
        Scout("default_B01", "DEFAULT_B01", new { require_value = 100_000 }),
        Scout("igr", "IGR_A01", new { require_grade = 2, require_grade_count = 2 }),
        Scout("vip", "VIP_A01", new { require_season = "88", require_season_count = 2 }),
        Scout("event", "EVENT_A01", new { require_season = "93,30,27,71,51,61,89,48,31,33", require_season_count = 2 }),
        Scout("vvip", "VVIP_A01", new { require_value = 1_000_000_000 }),
    ];

    private static object Scout(string id, string text, object quest) =>
        new { key = id, scoutid = id, scoutername = $"STR_SCOUTER_KR_{text}_NAME", scouterdesc = $"STR_SCOUTER_KR_{text}_DESC", @lock = false, quest };

    private static JsonObject Part(Manager m, string kind) => m.Details.Record?[kind] as JsonObject ?? [];
    private static int Count(JsonObject record, string key) => (int?)record[key] ?? 0;
    private static JsonArray Zeros => new(0, 0, 0, 0, 0);
}
