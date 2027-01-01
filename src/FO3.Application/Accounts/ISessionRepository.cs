using FO3.Domain.Accounts;

namespace FO3.Application.Accounts;

public interface ISessionRepository
{
    /// <summary>Keeps a new session; the account's older ones end.</summary>
    Task ReplaceAsync(Session session, CancellationToken ct = default);

    Task<long?> AccountOfAsync(string idHash, CancellationToken ct = default);
}
