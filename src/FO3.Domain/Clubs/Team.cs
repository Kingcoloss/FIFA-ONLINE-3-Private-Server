using FO3.Domain.Cards;

namespace FO3.Domain.Clubs;

/// <summary>
/// A club ready to be shown and played with: its team sheet filled up, its team colors and the
/// ratings the client will show. Built anew each time; changing it changes nothing in the save.
/// </summary>
public sealed class Team
{
    private readonly GameData _data;
    private readonly Dictionary<string, Card> _byId;

    /// <param name="mine">A player's club: it gets team colors and staff (a real team would have +4 for free).</param>
    private Team(GameData data, int teamId, IReadOnlyList<Card> cards, Squad squad, IReadOnlyList<Staff> working, bool mine)
    {
        (_data, TeamId, Cards, Working) = (data, teamId, cards, working);
        _byId = cards.ToDictionary(c => c.Id);
        InSquad = [.. squad.Positions.Select(p => p.Id)];
        Squad = Complete(squad);
        Colors = mine ? data.Colors.Active([.. Starters.Select(s => s.Starter)]) : [];
    }

    public static Team Of(GameData data, Manager m)
    {
        var slots = m.Club.StaffSlots.Take(Staff.Frames.Count).ToList();
        return new(data, m.TeamId, m.Cards, m.Club.Squad,
            [.. slots.Select(id => m.Club.Staffs.Find(s => s.Id == id)).OfType<Staff>().Where(s => s.Works).Distinct()], true);
    }

    /// <summary>A real team; an unknown one is empty.</summary>
    public static Team Of(GameData data, int teamId)
    {
        var roster = data.Rosters.Find(teamId);
        return new(data, teamId, roster is null ? [] : [.. roster.Cards.Select(c => c.ToCard())], roster?.Squad ?? new(), [], false);
    }

    public int TeamId { get; }
    public IReadOnlyList<Card> Cards { get; }
    public Squad Squad { get; }
    public IReadOnlyList<ActiveColor> Colors { get; }
    /// <summary>The staff in a role frame with contract left.</summary>
    public IReadOnlyList<Staff> Working { get; }
    /// <summary>The cards on the saved team sheet.</summary>
    private HashSet<string> InSquad { get; }

    /// <summary>The average rating of the eleven best cards: what a match that nobody plays is decided by.</summary>
    public double Strength => Cards.Count == 0 ? 60 : Cards.Select(RatingOf).OrderDescending().Take(11).Average();

    public int RatingOf(Card card) => card.Rating(_data.Cards);

    /// <summary>The starters' cards with their positions, in the squad's order.</summary>
    public IEnumerable<(Card Card, int Position)> Eleven => Starters.Select(s => (s.Card, s.Starter.Position));

    /// <summary>A card of the first team; one on the team sheet always is.</summary>
    public bool IsFirstTeam(Card card) => !card.SecondTeam || InSquad.Contains(card.Id);

    private IEnumerable<(Card Card, Starter Starter)> Starters => Squad.Eleven.Where(p => _byId.ContainsKey(p.Id))
        .Select(p => (_byId[p.Id], new Starter(_byId[p.Id].Spid, _byId[p.Id].Grade, p.Pos)));

    /// <summary>
    /// FW, MF and DF as the lobby shows them: the average of the ratings the squad list shows, each at
    /// the player's place with his grade, level, team color and the staff's boost.
    /// </summary>
    public IReadOnlyDictionary<string, int> LineRatings(bool withBoosts = true)
    {
        var ratings = Starters.Select(s => (Line: Positions.Line(s.Starter.Position), Rating: Rating(s.Card, s.Starter, withBoosts))).ToLookup(r => r.Line, r => r.Rating);
        return new[] { "DF", "MF", "FW" }.ToDictionary(l => l,
            l => ratings[l.ToLowerInvariant()] is var line && line.Any() ? (int)Math.Round(line.Average()) : 0);
    }

    private int Rating(Card card, Starter at, bool withBoosts)
    {
        if (_data.Cards.Find(card.Spid) is not { } info)
            return 0;
        var add = Positions.Rated.ToDictionary(s => s, _ => Grades.Boost(card.Grade) + Levels.Player.Shown(card.Level) - 1);
        if (withBoosts)
        {
            var line = Positions.Line(at.Position);
            foreach (var boost in _data.Colors.BoostsOf(at, Colors))
                Add(boost.Type, boost.Amount);
            foreach (var effect in Working.Where(s => s.Boosts(line)).SelectMany(s => s.Effect))
                Add(effect.Effect, effect.Amount);
        }
        return Positions.Weights(at.Position).Sum(w => w.Weight * (info[w.Stat] + add[w.Stat])) / 100;

        void Add(string type, int amount)
        {
            foreach (var stat in Positions.Rated)
                if (type == "ovr" || stat.ToString().Equals(type, StringComparison.OrdinalIgnoreCase))
                    add[stat] += amount;
        }
    }

    /// <summary>
    /// Eleven starters and seven on the bench, one card per player. A hole takes the best substitute
    /// and the bench the best cards of the first team; every set piece has a starter.
    /// </summary>
    public Squad Complete(Squad saved)
    {
        var squad = saved.Copy();
        var positions = squad.Positions;
        var taken = positions.Select(p => PlayerOf(p.Spid)).ToHashSet();
        var spare = Cards.Where(IsFirstTeam).OrderByDescending(c => c.Rating(_data.Cards)).Where(c => taken.Add(PlayerOf(c.Spid)))
            .Select(c => new SquadPosition { Id = c.Id, Spid = c.Spid, Pos = Positions.Sub }).ToList();

        var formation = _data.Formations.Find(squad.Formation) ?? Rosters.Standard;
        var filled = squad.Eleven.Select(p => p.Pos).ToHashSet();
        var holes = formation.Positions.Where(p => !filled.Contains(p)).Take(Math.Max(0, 11 - filled.Count));
        var substitutes = positions.Where(p => p.Pos == Positions.Sub).OrderByDescending(p => _byId.GetValueOrDefault(p.Id)?.Rating(_data.Cards) ?? _data.Cards.Rating(p.Spid));
        foreach (var (hole, player) in holes.Zip([.. substitutes, .. spare]))
        {
            (player.Pos, player.Starting) = (hole, null);
            if (!positions.Contains(player))
                positions.Add(player);
        }
        positions.AddRange(spare.Except(positions).Take(Math.Max(0, 7 - positions.Count(p => p.Pos == Positions.Sub))).ToList());

        foreach (var p in squad.Eleven.Where(p => p.Starting is not { Length: >= 4 }))
        {
            var spot = formation.Positions.ToList().IndexOf(p.Pos) is >= 0 and var i ? formation.Offsets[i] : new PitchSpot(0.5, 0.5);
            p.Starting = [1, 1, spot.X, spot.Y];
        }

        var eleven = squad.Eleven.Select(p => p.Id).ToList();
        var last = eleven.TakeLast(Squad.KickerCount).ToList();
        squad.Kickers = [.. Enumerable.Range(0, Squad.KickerCount).Select(i => squad.Kickers.ElementAtOrDefault(i) ?? "")
            .Select((k, i) => eleven.Contains(k) || eleven.Count == 0 ? k : last[i % last.Count])];
        return squad;
    }

    private static int PlayerOf(int spid) => spid % 1_000_000;
}
