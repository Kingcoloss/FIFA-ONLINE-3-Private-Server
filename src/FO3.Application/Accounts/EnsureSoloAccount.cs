using FO3.Application.Abstractions;
using FO3.Domain.Accounts;

namespace FO3.Application.Accounts;

/// <summary>At start: a Solo server with no account yet gets its one account. A Private server gets none.</summary>
public sealed class EnsureSoloAccount(IAccountRepository accounts, IClock clock)
{
    public const string AccountName = "solo";

    /// <summary>True when the account was made now.</summary>
    public async Task<bool> RunAsync(DeployMode mode, CancellationToken ct = default)
    {
        if (mode != DeployMode.Solo || await accounts.AnyAsync(ct))
            return false;
        await accounts.AddAsync(new Account(AccountName, clock.UtcNow), ct);
        return true;
    }
}
