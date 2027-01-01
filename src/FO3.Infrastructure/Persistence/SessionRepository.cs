using FO3.Application.Accounts;
using FO3.Domain.Accounts;
using Microsoft.EntityFrameworkCore;

namespace FO3.Infrastructure.Persistence;

public sealed class SessionRepository(Fo3DbContext db) : ISessionRepository
{
    public async Task ReplaceAsync(Session session, CancellationToken ct = default)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await db.Sessions.Where(s => s.AccountId == session.AccountId).ExecuteDeleteAsync(ct);
        db.Sessions.Add(session);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
    }

    public Task<long?> AccountOfAsync(string idHash, CancellationToken ct = default) =>
        db.Sessions.Where(s => s.IdHash == idHash).Select(s => (long?)s.AccountId).SingleOrDefaultAsync(ct);
}
