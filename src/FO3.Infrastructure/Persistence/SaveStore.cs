using FO3.Application.Saves;
using FO3.Domain.Clubs;
using Microsoft.EntityFrameworkCore;

namespace FO3.Infrastructure.Persistence;

public sealed class SaveStore(Fo3DbContext db) : ISaveStore
{
    public async Task<Save> ReadAsync(long accountId, CancellationToken ct = default) =>
        await WithParts(db.Saves.AsNoTracking()).SingleOrDefaultAsync(s => EF.Property<long>(s, SaveModel.AccountId) == accountId, ct) ?? new();

    public async Task<T> ChangeAsync<T>(long accountId, Func<Save, T> change, CancellationToken ct = default)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        // the account's row stays locked until the commit: the next change of this save waits here
        await db.Database.ExecuteSqlAsync($"SELECT 1 FROM accounts WHERE id = {accountId} FOR UPDATE", ct);
        var save = await WithParts(db.Saves).SingleOrDefaultAsync(s => EF.Property<long>(s, SaveModel.AccountId) == accountId, ct);
        if (save is null)
            Add(accountId, save = new());
        var result = change(save);
        await StoreAsync(save, ct);
        await transaction.CommitAsync(ct);
        return result;
    }

    public async Task ReplaceAsync(long accountId, Save save, CancellationToken ct = default)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlAsync($"SELECT 1 FROM accounts WHERE id = {accountId} FOR UPDATE", ct);
        await db.Saves.Where(s => EF.Property<long>(s, SaveModel.AccountId) == accountId).ExecuteDeleteAsync(ct);
        Add(accountId, save);
        await StoreAsync(save, ct);
        await transaction.CommitAsync(ct);
    }

    private static IQueryable<Save> WithParts(IQueryable<Save> saves) => saves
        .Include(s => s.Managers.OrderBy(m => m.Slot))
        .ThenInclude(m => m.Cards.OrderBy(c => EF.Property<int>(c, SaveModel.Order)))
        .AsSplitQuery();

    private void Add(long accountId, Save save)
    {
        db.Entry(save).Property(SaveModel.AccountId).CurrentValue = accountId;
        db.Saves.Add(save);
    }

    private async Task StoreAsync(Save save, CancellationToken ct)
    {
        db.ChangeTracker.DetectChanges();
        // once is enough: for each card again it would compare the manager and the whole save with what they were
        db.ChangeTracker.AutoDetectChangesEnabled = false;
        foreach (var manager in save.Managers)
            for (var i = 0; i < manager.Cards.Count; i++)
                db.Entry(manager.Cards[i]).Property(SaveModel.Order).CurrentValue = i;
        await db.SaveChangesAsync(ct);
    }
}
