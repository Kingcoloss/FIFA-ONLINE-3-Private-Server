using FO3.Domain.Accounts;
using FO3.Domain.Clubs;
using Microsoft.EntityFrameworkCore;

namespace FO3.Infrastructure.Persistence;

public sealed class Fo3DbContext(DbContextOptions<Fo3DbContext> options) : DbContext(options)
{
    public DbSet<Account> Accounts => Set<Account>();
    public DbSet<Session> Sessions => Set<Session>();
    public DbSet<Save> Saves => Set<Save>();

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
        model.Entity<Session>(s =>
        {
            s.ToTable("sessions");
            s.HasKey(x => x.IdHash);
            s.Property(x => x.IdHash).HasColumnName("id_hash").HasMaxLength(64);
            s.Property(x => x.AccountId).HasColumnName("account_id");
            s.Property(x => x.CreatedAt).HasColumnName("created_at");
            s.HasOne<Account>().WithMany().HasForeignKey(x => x.AccountId);
        });
        SaveModel.Configure(model);
    }
}
