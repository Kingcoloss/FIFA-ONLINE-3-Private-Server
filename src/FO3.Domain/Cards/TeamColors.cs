namespace FO3.Domain.Cards;

/// <summary>Adds Amount to a stat ("ovr": to every stat) of the players of a line, or of all.</summary>
public sealed record Boost(string Type, int Amount, string? Target = null);

/// <summary>What a color gives when CountMin to CountMax players of the eleven count for it.</summary>
public sealed record BoostGroup(int CountMin, int CountMax, IReadOnlyList<Boost> Boosts);

public enum TeamColorType { Club, Nation, Grade, Special }

/// <param name="Id">The client's id of the color.</param>
/// <param name="TeamId">The club, the nation or (special) the color itself; -1: any.</param>
/// <param name="Grade">For an upgrade color: the + its players need.</param>
/// <param name="Name">A key of the client's texts, or the text itself.</param>
public sealed record TeamColor(int Id, TeamColorType Type, string Name, string Description, int TeamId, int? Grade, IReadOnlyList<BoostGroup> Groups);

/// <summary>A color an eleven meets, at a tier (an index into its groups).</summary>
public sealed record ActiveColor(TeamColor Color, int Tier, int TeamId);

/// <summary>A starter: his card, his grade and his position.</summary>
public sealed record Starter(int Spid, int Grade, int Position);

/// <summary>The team colors of the client's cards: which exist and which ones an eleven meets.</summary>
public sealed class TeamColors
{
    private readonly CardCatalog _cards;
    private readonly Dictionary<int, HashSet<int>> _specialCards = []; // color id -> spids
    private readonly TeamColor _anyClub, _anyNation;

    public TeamColors(CardCatalog cards)
    {
        _cards = cards;
        var byRating = cards.All.Where(c => cards.Market.Contains(c.Spid)).OrderByDescending(c => c.Rating).ToList();
        _anyClub = new(TeamColorTable.AnyClub, TeamColorType.Club, Key(TeamColorTable.AnyClub), "Pemain dari klub yang sama", -1, null, TeamColorTable.ClubGroups);
        _anyNation = new(TeamColorTable.AnyNation, TeamColorType.Nation, Key(TeamColorTable.AnyNation), "Pemain dari negara yang sama", -1, null, TeamColorTable.Groups);
        List<TeamColor> all =
        [
            _anyClub,
            _anyNation,
            .. TeamColorTable.Upgrades.Select(u => new TeamColor(u.Id, TeamColorType.Grade, u.Name, $"Pemain grade +{u.Grade} ke atas", -1, u.Grade, u.Groups)),
            .. TeamColorTable.Clubs.Select(c => new TeamColor(c.Id, TeamColorType.Club, Key(c.Id), "Pemain klub ini (sekarang atau dulu)", c.Club, null,
                WithBoost(TeamColorTable.ClubGroups, c.Boost))),
            .. TeamColorTable.Nations.Select(n => new TeamColor(n.Id, TeamColorType.Nation, Key(n.Id), "Pemain dari negara ini", n.Nation, null,
                WithBoost(TeamColorTable.Groups, n.Boost))),
        ];
        foreach (var (label, codes) in TeamColorTable.Seasons)
        {
            var id = TeamColorTable.Season + codes[0];
            _specialCards[id] = [.. cards.All.Where(c => codes.Contains(c.Season)).Select(c => c.Spid)];
            var (name, groups) = TeamColorTable.SeasonNames.TryGetValue(codes[0], out var named)
                ? (named.Name, SpecialGroups(named.Boost, 5)) : ($"Season {label}", TeamColorTable.Groups);
            all.Add(new(id, TeamColorType.Special, name, $"Pemain season {label}", id, null, groups));
        }
        foreach (var s in TeamColorTable.Specials)
        {
            List<CardInfo> counted = s.Best is { } best ? [.. byRating.Where(c => s.Counts(cards, c)).Take(best)] : [.. cards.All.Where(c => s.Counts(cards, c))];
            _specialCards[s.Id] = [.. counted.Select(c => c.Spid)];
            var players = counted.Select(c => c.PlayerId).Distinct().Count();
            if (players > 0) // a color no card counts for is left out
                all.Add(new(s.Id, TeamColorType.Special, s.Name, s.Description, s.Id, null, SpecialGroups(s.Boost, Math.Min(5, players))));
        }
        All = all;
    }

    public IReadOnlyList<TeamColor> All { get; }

    /// <summary>The cards that count for a special color.</summary>
    public IReadOnlySet<int> CardsOf(TeamColor special) => _specialCards[special.Id];

    /// <summary>
    /// The colors an eleven meets, counting each player once (TeamColorController.updatePlayerCount):
    /// the color of any club or nation with enough players, the named ones, and the upgrade colors.
    /// </summary>
    public IReadOnlyList<ActiveColor> Active(IReadOnlyList<Starter> eleven)
    {
        Dictionary<int, int> clubs = [], nations = [], specials = [];
        foreach (var card in eleven.Select(s => _cards.Find(s.Spid)).OfType<CardInfo>().DistinctBy(c => c.PlayerId))
        {
            foreach (var club in _cards.FormerClubs(card.PlayerId).Append(card.ClubId).Distinct())
                Count(clubs, club);
            Count(nations, card.Nationality);
            foreach (var (id, spids) in _specialCards)
                if (spids.Contains(card.Spid))
                    Count(specials, id);
        }

        var active = new List<ActiveColor>();
        foreach (var (generic, counts) in new[] { (_anyClub, clubs), (_anyNation, nations) })
            foreach (var (team, n) in counts.Where(c => c.Key > 0).OrderBy(c => c.Key))
                Add(generic, n, team);
        foreach (var color in All.Where(c => c.Type != TeamColorType.Grade && c.TeamId != -1))
            Add(color, (color.Type switch
            {
                TeamColorType.Special => specials,
                TeamColorType.Club => clubs,
                _ => nations,
            }).GetValueOrDefault(color.TeamId), color.TeamId);
        foreach (var color in All.Where(c => c.Type == TeamColorType.Grade))
            Add(color, eleven.Count(s => s.Grade >= color.Grade), -1);
        return active;

        void Add(TeamColor color, int players, int team)
        {
            for (var tier = 0; tier < color.Groups.Count; tier++)
                if (players >= color.Groups[tier].CountMin && players <= color.Groups[tier].CountMax)
                {
                    active.Add(new(color, tier, team));
                    return;
                }
        }
        static void Count(Dictionary<int, int> counts, int key) => counts[key] = counts.GetValueOrDefault(key) + 1;
    }

    /// <summary>
    /// What the client adds to a starter's attributes: the best of his club, nation and special
    /// colors, and the best of his upgrade colors (getBoostStatPoint sums the boosts of his line).
    /// </summary>
    public IEnumerable<Boost> BoostsOf(Starter starter, IReadOnlyList<ActiveColor> active)
    {
        var card = _cards.Find(starter.Spid);
        var line = Positions.Line(starter.Position);
        Dictionary<bool, (int Points, IReadOnlyList<Boost> Boosts)> best = [];
        foreach (var a in active.Where(Fits))
        {
            List<Boost> boosts = [.. a.Color.Groups[a.Tier].Boosts.Where(b => b.Target is null || b.Target == line)];
            var points = boosts.Sum(b => b.Amount * (b.Type == "ovr" ? Positions.Rated.Count : 1));
            var upgrade = a.Color.Type == TeamColorType.Grade;
            if (points > best.GetValueOrDefault(upgrade).Points)
                best[upgrade] = (points, boosts);
        }
        return best.Values.SelectMany(b => b.Boosts);

        bool Fits(ActiveColor a) => a.Color.Type switch
        {
            TeamColorType.Grade => starter.Grade >= a.Color.Grade,
            TeamColorType.Nation => card?.Nationality == a.TeamId,
            TeamColorType.Club => card is not null && _cards.PlaysOrPlayedAt(card, a.TeamId),
            _ => _specialCards[a.Color.Id].Contains(starter.Spid),
        };
    }

    private static string Key(int id) => $"TEAMCOLOR_ATTRIBUTES_TEAM{id}";

    private static BoostGroup[] WithBoost(IEnumerable<BoostGroup> groups, (string Line, string Stat, int Amount) boost) =>
        [.. groups.Select(g => g with { Boosts = [.. g.Boosts, new Boost(boost.Stat, boost.Amount, boost.Line == "" ? null : boost.Line)] })];

    /// <summary>5-6, 7-8 and 9-11 players, up to the boost's OVR (else +3 and the stat on top); with fewer than 5 such players: all of them.</summary>
    private static BoostGroup[] SpecialGroups((string Line, string Stat, int Amount) boost, int players)
    {
        var top = boost.Stat == "ovr" ? boost.Amount : 3;
        BoostGroup[] groups = players < 5 ? [Tier(players, 11, top)] : [Tier(5, 6, Math.Max(1, top - 2)), Tier(7, 8, Math.Max(1, top - 1)), Tier(9, 11, top)];
        return boost.Stat == "ovr" ? groups : WithBoost(groups, boost);

        static BoostGroup Tier(int from, int to, int amount) => new(from, to, [new Boost("ovr", amount)]);
    }
}
