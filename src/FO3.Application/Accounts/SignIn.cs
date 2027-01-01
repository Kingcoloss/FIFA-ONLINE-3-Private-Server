using System.Security.Cryptography;
using System.Text;
using FO3.Application.Abstractions;
using FO3.Domain.Accounts;

namespace FO3.Application.Accounts;

/// <summary>Who is playing: a sign-in makes a session, and a session id leads back to its account.</summary>
public sealed class SignIn(IAccountRepository accounts, ISessionRepository sessions, IClock clock)
{
    public sealed record Result(string SessionId, long AccountId);

    /// <summary>
    /// The launcher's token for a new session. Solo has one account and asks for nothing. Private
    /// has no tokens yet (they come with its accounts, phase F), so nobody gets in: null.
    /// </summary>
    public async Task<Result?> RunAsync(DeployMode mode, CancellationToken ct = default)
    {
        if (mode != DeployMode.Solo)
            return null;
        var account = await accounts.SoloAsync(ct);
        var id = RandomNumberGenerator.GetHexString(32, lowercase: true);
        await sessions.ReplaceAsync(new Session(Hash(id), account.Id, clock.UtcNow), ct);
        return new Result(id, account.Id);
    }

    /// <summary>The account behind a request's session id, or null.</summary>
    public async Task<long?> AccountOfAsync(string? sessionId, CancellationToken ct = default) =>
        string.IsNullOrEmpty(sessionId) ? null : await sessions.AccountOfAsync(Hash(sessionId), ct);

    private static string Hash(string id) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(id)));
}
