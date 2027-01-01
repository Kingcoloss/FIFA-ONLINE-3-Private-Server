using System.Text.Json.Nodes;
using FO3.Domain.Cards;
using FO3.Domain.Clubs;

namespace FO3.Server.Game;

/// <summary>What the game asks on its way into the lobby and while it stands there.</summary>
public static class LobbyEndpoints
{
    private static readonly int[] TimesOfDay = [1, 3], Weathers = [0, 1, 2, 3]; // day, night; clear, rain, snow, overcast

    public static void MapLobby(this IEndpointRouteBuilder game, ResponseFiles files)
    {
        var account = (JsonObject)JsonNode.Parse(files["account_base"])!;
        JsonObject Options(Turn t) => GameOptions.Shown(t.Save.Details, (JsonObject)account["option"]!);

        game.MapRead("/account", t =>
        {
            var body = (JsonObject)account.DeepClone();
            body["option"] = Options(t);
            return body;
        });
        // the client takes the options back out of the first resource, or it returns to the ones of the sign-in
        game.MapChange("/account/option", t =>
        {
            GameOptions.Store(t.Save.Details, t.Request.Body);
            return new { result = true, resources = (object[])[new { uri = "/account/option", body = Options(t) }] };
        });

        game.MapRead("/coach/me", t => t.Save.Current is { } m ? CoachMe.Body(t, m) : null);
        // without /coach/me the lobby stays black; without the notifications the messenger never starts
        game.MapRead("/coach/me/onready", t => t.Save.Current is null ? null
            : CoachMe.Changed(t, new { uri = "/inbox/my/notifications", body = Array.Empty<object>() }));

        game.MapRead("/stadium/list", t => Stadiums.Playable.Select(id => new
        {
            id, name = t.Data.Stadiums.NameOf(id), todWeatherAvailables = TimesOfDay.ToDictionary(tod => tod, _ => Weathers),
        }).OrderBy(s => s.name.ToLowerInvariant(), StringComparer.Ordinal));
        game.MapRead("/stadium/{id:int}", t => ClubShapes.Stadium(t.Data, t.Number("id")));

        // a special color lists its cards: only the player's own, all of them would be megabytes
        game.MapRead("/static/info/teamcolor", t =>
        {
            var owned = t.Save.Current?.Cards.Select(c => c.Spid).Distinct().Order().ToList() ?? [];
            return new
            {
                teamColors = t.Data.Colors.All.Select(c => new
                {
                    teamcolorid = c.Id, type = c.Type.ToString().ToLowerInvariant(), name = c.Name, description = c.Description, grade = c.Grade,
                    teamid = ClubShapes.TeamIdOf(c, c.TeamId),
                    boostgroups = c.Groups.Select(g => new { count_min = g.CountMin, count_max = g.CountMax, boosts = g.Boosts }),
                }),
                teamColorSpecials = t.Data.Colors.All.Where(c => c.Type == TeamColorType.Special)
                    .ToDictionary(c => c.Id, c => owned.Where(t.Data.Colors.CardsOf(c).Contains)),
            };
        });
    }

    /// <summary>
    /// Features of phase C, each as the client reads an empty one: {} where it expects a list crashes it.
    /// Their menu entries are left out of responses/account_base.json.
    /// </summary>
    public static void MapSwitchedOff(this IEndpointRouteBuilder game)
    {
        game.MapRead("/achievement/me", _ => new { summary = new { done = 0, total = 0, rewardable = 0 }, achievement = None, quest = None });
        game.MapRead("/static/info/ACHIEVEMENT", _ => new { list = None, mixed = new { } });
        // this week's end and the next one's
        game.MapRead("/static/info/request", t => new
        {
            expire = new[] { 7, 14 }.Select(days => ClubShapes.W3c(t.Now.AddDays(days))), current = None, next = None,
        });
        game.MapRead("/contact/list", _ => new { friends = None, newfriends = None, requesting = None, requested = None, groups = None });
        game.MapRead("/ladder/my/info", t =>
        {
            var month = new DateTimeOffset(t.Now.UtcDateTime.Year, t.Now.UtcDateTime.Month, 1, 0, 0, 0, TimeSpan.Zero);
            return new { sid = month.ToString("yyyyMM"), start = ClubShapes.W3c(month), next = ClubShapes.W3c(month.AddMonths(1)) };
        });
        game.MapRead("/ladder/leaderboard", _ => Enumerable.Repeat(None, CoachMe.Ladders));
        game.MapRead("/transfer/my/offer/list", _ => new
        {
            offerexpireoffset = 86_400_000, offers = None, boost = new { igr = 0.2, vip = 0.3, @event = 0, item = 0, discountlimit = 0 },
        });
        foreach (var list in (string[])["/shop/list", "/shop/list/GPSHOP", "/monthlypack"])
            game.MapRead(list, _ => None);
    }

    private static object[] None { get; } = [];
}
