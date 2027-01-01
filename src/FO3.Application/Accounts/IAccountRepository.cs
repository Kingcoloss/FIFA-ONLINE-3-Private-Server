using FO3.Domain.Accounts;

namespace FO3.Application.Accounts;

public interface IAccountRepository
{
    Task<bool> AnyAsync(CancellationToken ct = default);
    Task AddAsync(Account account, CancellationToken ct = default);

    /// <summary>The Solo server's account: the one made at the first start.</summary>
    Task<Account> SoloAsync(CancellationToken ct = default);
}
