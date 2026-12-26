using FO3.Domain.Accounts;
using Microsoft.EntityFrameworkCore;

namespace FO3.Infrastructure.Persistence;

public sealed class Fo3DbContext(DbContextOptions<Fo3DbContext> options) : DbContext(options)
{
    public DbSet<Account> Accounts => Set<Account>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.Entity<Account>(a =>
        {
            a.ToTable("accounts");
            a.Property(x => x.Id).HasColumnName("id");
            a.Property(x => x.Name).HasColumnName("name").HasMaxLength(64);
            a.Property(x => x.CreatedAt).HasColumnName("created_at");
            a.HasIndex(x => x.Name).IsUnique();
        });
    }
}
