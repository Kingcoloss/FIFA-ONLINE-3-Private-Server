namespace FO3.Domain.Accounts;

/// <summary>One person who plays on this server. Clubs, cards and records hang off it (phase B).</summary>
public sealed class Account
{
    public Account(string name, DateTimeOffset createdAt)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        Name = name;
        CreatedAt = createdAt;
    }

    /// <summary>Given by the database. A number, because the client's sign-in answer carries a numeric uid.</summary>
    public long Id { get; private set; }
    public string Name { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
}
