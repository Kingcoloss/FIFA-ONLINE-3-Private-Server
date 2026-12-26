using FO3.Domain.Accounts;

namespace FO3.Application.Accounts;

public interface IAccountRepository
{
    Task<bool> AnyAsync(CancellationToken ct = default);
    Task AddAsync(Account account, CancellationToken ct = default);
}
