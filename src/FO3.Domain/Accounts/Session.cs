namespace FO3.Domain.Accounts;

/// <summary>
/// One sign-in of an account. The game gets the session's id as the cookie connect.sid and sends it
/// back on every later request (docs/phase-a-spikes.md, S1); only its hash is kept here.
/// </summary>
public sealed class Session
{
    public Session(string idHash, long accountId, DateTimeOffset createdAt)
    {
        IdHash = idHash;
        AccountId = accountId;
        CreatedAt = createdAt;
    }

    public string IdHash { get; private set; }
    public long AccountId { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
}
