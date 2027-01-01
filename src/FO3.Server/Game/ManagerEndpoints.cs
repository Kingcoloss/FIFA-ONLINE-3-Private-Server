using FO3.Domain.Clubs;

namespace FO3.Server.Game;

/// <summary>The screens before the lobby: the player's managers, making, deleting and choosing one.</summary>
public static class ManagerEndpoints
{
    public static void MapManagers(this IEndpointRouteBuilder game)
    {
        game.MapRead("/coaches", Managers);

        // the order of the client: the players are picked first, then the manager is made, then chosen
        game.MapChange("/coach/{slot:int:range(0,1)}/new/step/3", t =>
        {
            if (TeamOf(t) is not { } roster)
                return null;
            t.Save.Details.NewClub = new(t.Number("slot"), roster.Info.TeamId, t.Request.Ints("spids"));
            return new { result = true, team = NewTeam(roster, t.Save.Details.NewClub.Players(roster), Save.NewSquad(t.Data, roster, t.Save.Details.NewClub), null) };
        });
        game.MapChange("/coach/{slot:int:range(0,1)}", t =>
        {
            t.Save.RemoveDeletedManagers(t.Now);
            // the client only lets a slot be used that is empty or whose manager is gone for good
            if (TeamOf(t) is not { } roster || t.Save.InSlot(t.Number("slot")) is { IsActive: true })
                return null;
            t.Save.Appoint(t.Data, t.Number("slot"), t.Request.Text("coachName"), roster, t.Now);
            return new { result = true };
        });
        // the client takes the id of the manager out of the first resource
        game.MapChange("/coach/{slot:int:range(0,1)}/default", t =>
        {
            if (t.Save.InSlot(t.Number("slot")) is not { IsActive: true } manager)
                return null;
            t.Save.CurrentManagerId = manager.Id;
            manager.BalanceFirstTeam(t.Data);
            return CoachMe.Changed(t);
        });
        // PUT /coach/<slot>/postponed deletes, DELETE /coach/<id>/postponed takes it back while there is time
        game.MapChange("/coach/{key}/postponed", t =>
        {
            t.Save.RemoveDeletedManagers(t.Now);
            if (t.Save.Managers.Find(m => m.Id == t["key"] || m.Slot.ToString() == t["key"]) is not { } manager)
                return new { result = false, reason = "already removed" };
            manager.DeletedAt = t.Request.Method == "DELETE" ? null : t.Now + Manager.RestoreTime;
            return new { result = true };
        });

        // a real team's players: what "Other team" shows before a manager takes it
        game.MapRead("/static/info/authentic/team/{kind:regex(^(licensed|all)$)}/{team:int}", t => t.Data.Rosters.Find(t.Number("team")) is { } roster
            ? new { teamid = roster.Info.TeamId, summary = ClubShapes.Summary(roster), team = NewTeam(roster, roster.Cards, roster.Squad, [Rosters.Standard]), kit = ClubShapes.Kit(roster.Info.TeamId) }
            : null);
        game.MapRead("/static/info/team/summary/{team:int}", t => t.Data.Rosters.Find(t.Number("team")) is { } roster
            ? new
            {
                id = roster.Info.TeamId, summary = ClubShapes.Summary(roster), kit = ClubShapes.Kit(roster.Info.TeamId),
                stadium = ClubShapes.Stadium(t.Data, t.Data.Stadiums.HomeOf(roster.Info.TeamId)),
            }
            : null);

        // the steppers nation, league and club; a league's own clubs are the ones its calendar will have
        game.MapRead("/static/db/SORTNATION", t => t.Data.Leagues.Nations.Select(n => n.NationId));
        game.MapRead("/static/db/SORTLEAGUE", t => t.Data.Leagues.Nations.ToDictionary(n => n.NationId, n => n.Leagues.Select(l => l.LeagueId)));
        game.MapRead("/static/db/SORTTEAM", t =>
        {
            var teams = t.Data.Leagues.Nations.SelectMany(n => n.Leagues).ToDictionary(l => l.LeagueId, l => l.Teams);
            if (t.Save.Current is { } m && t.Data.Rosters.Find(m.TeamId) is { } mine)
                teams[mine.Info.LeagueId] = t.Data.Leagues.Opponents(mine.Info.LeagueId, m.TeamId);
            return teams;
        });
    }

    /// <summary>The team a request names as "id".</summary>
    private static Roster? TeamOf(Turn t) => t.Data.Rosters.Find(t.Request.Int("id") ?? 0);

    private static object Managers(Turn t)
    {
        t.Save.RemoveDeletedManagers(t.Now);
        return new
        {
            coachlist = t.Save.Managers.Select(m => new
            {
                _id = m.Id, slot = m.Slot, name = m.Name, teamid = m.TeamId, appat = ClubShapes.W3c(m.AppointedAt),
                state = m.IsActive ? "active" : "postpone",
                hideat = m.DeletedAt is { } gone ? ClubShapes.W3c(gone) : null, recoveryperiod = (int)Manager.RestoreTime.TotalSeconds,
                levelinfo = ClubShapes.Level(Levels.Manager, m.Level, m.Exp),
                teamvalue = new { val = m.Cards.Sum(c => c.Price(t.Data.Cards)) },
                summary = ClubShapes.Summary(t.Data, Team.Of(t.Data, m)),
                frontplayer = FrontPlayer(t, m),
            }),
            defaultcoachid = t.Save.Managers.Exists(m => m.IsActive && m.Id == t.Save.CurrentManagerId) ? t.Save.CurrentManagerId : "",
        };
    }

    /// <summary>The player who stands on the screen: the club's most valuable one. Without him it is the engine's own, from Barcelona.</summary>
    private static object? FrontPlayer(Turn t, Manager m) => m.Cards.MaxBy(c => c.Price(t.Data.Cards)) is { } best
        ? new
        {
            id = best.Id, spid = best.Spid, jersey = best.Jersey, staticdata = new { preferredposition1 = t.Data.Cards.Find(best.Spid)?.Position ?? 25 },
            kit = new { home = new { id = ClubShapes.KitId(m.TeamId, 0) }, goalie = new { id = ClubShapes.KitId(m.TeamId, 2) } },
        }
        : null;

    /// <summary>A real team's players as the screens that make a manager read them: nobody's cards yet, known by their spid.</summary>
    private static object NewTeam(Roster roster, IEnumerable<RosterCard> players, Squad squad, Formation[]? formations) => new
    {
        teamid = roster.Info.TeamId, captain = squad.Captain, formations,
        squad = new
        {
            positions = squad.Positions.Select(p => new { spid = p.Spid, pos = p.Pos, starting = p.Starting }),
            captain = int.Parse(squad.Captain), kickers = squad.Kickers.Select(int.Parse), formation = squad.Formation,
        },
        players = players.Select(c => new
        {
            id = c.Info.Spid.ToString(), spid = c.Info.Spid, expandme = "player", price = c.Info.OverallRating, jersey = c.Jersey, jerseyname = c.Info.JerseyName,
        }),
    };
}
