using FO3.Application.Accounts;
using FO3.Domain.Accounts;
using Microsoft.EntityFrameworkCore;

namespace FO3.Infrastructure.Persistence;

public sealed class AccountRepository(Fo3DbContext db) : IAccountRepository
{
    public Task<bool> AnyAsync(CancellationToken ct = default) => db.Accounts.AnyAsync(ct);

    public async Task AddAsync(Account account, CancellationToken ct = default)
    {
        db.Accounts.Add(account);
        await db.SaveChangesAsync(ct);
    }
}
