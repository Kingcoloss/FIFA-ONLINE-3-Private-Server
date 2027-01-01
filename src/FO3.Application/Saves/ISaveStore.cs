using FO3.Domain.Clubs;

namespace FO3.Application.Saves;

public interface ISaveStore
{
    /// <summary>The save as it is now; changing it changes nothing.</summary>
    Task<Save> ReadAsync(long accountId, CancellationToken ct = default);

    /// <summary>
    /// Changes the save and stores it, all of it or nothing. One change at a time per account, so
    /// that two requests of one game never overwrite each other.
    /// </summary>
    Task<T> ChangeAsync<T>(long accountId, Func<Save, T> change, CancellationToken ct = default);

    /// <summary>Puts another save in the place of the account's.</summary>
    Task ReplaceAsync(long accountId, Save save, CancellationToken ct = default);
}
