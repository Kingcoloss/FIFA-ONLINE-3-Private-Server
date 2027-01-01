namespace FO3.Domain.Cards;

/// <summary>All the cards of the client, in memory, and what can be looked up about them.</summary>
public sealed class CardCatalog
{
    private static readonly HashSet<int> NoClubs = [];
    private readonly Dictionary<int, CardInfo> _bySpid;
    private readonly Dictionary<int, HashSet<int>> _formerClubs;

    /// <param name="cards">Every card, by rising spid.</param>
    /// <param name="named">The ids of the players that have a name in the client.</param>
    /// <param name="history">(player, club) of every former club.</param>
    public CardCatalog(IEnumerable<CardInfo> cards, IReadOnlySet<int> named, IEnumerable<(int PlayerId, int ClubId)> history)
    {
        All = [.. cards];
        _bySpid = All.ToDictionary(c => c.Spid);
        _formerClubs = history.GroupBy(h => h.PlayerId).ToDictionary(g => g.Key, g => g.Select(h => h.ClubId).ToHashSet());
        // what the client's own Market search can show; season 0 is the engine's template cards
        Market = All.Where(c => c.Transferable && c.Season > 0 && named.Contains(c.PlayerId)).Select(c => c.Spid).ToHashSet();
    }

    public IReadOnlyList<CardInfo> All { get; }
    /// <summary>The cards that can be traded, won or bought.</summary>
    public IReadOnlySet<int> Market { get; }

    public CardInfo? Find(int spid) => _bySpid.GetValueOrDefault(spid);
    public IReadOnlySet<int> FormerClubs(int playerId) => _formerClubs.GetValueOrDefault(playerId, NoClubs);
    public bool PlaysOrPlayedAt(CardInfo card, int clubId) => card.ClubId == clubId || FormerClubs(card.PlayerId).Contains(clubId);

    /// <summary>The rating the client shows for a card, 0 for one it does not have.</summary>
    public int Rating(int spid) => Find(spid)?.Rating ?? 0;
}
