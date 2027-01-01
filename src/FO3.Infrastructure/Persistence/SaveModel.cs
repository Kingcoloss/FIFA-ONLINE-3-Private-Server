using System.Linq.Expressions;
using System.Text.Json;
using FO3.Domain.Accounts;
using FO3.Domain.Clubs;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FO3.Infrastructure.Persistence;

/// <summary>
/// The save's tables: what is asked for across accounts or changes on its own has a column, the
/// rest is JSON with the names of state.json.
/// </summary>
internal static class SaveModel
{
    public const string AccountId = "AccountId", ManagerId = "ManagerId", Order = "Order";

    public static void Configure(ModelBuilder model)
    {
        model.Entity<Save>(s =>
        {
            s.ToTable("saves");
            s.Property<long>(AccountId).HasColumnName("account_id").ValueGeneratedNever();
            s.HasKey(AccountId);
            s.HasOne<Account>().WithOne().HasForeignKey<Save>(AccountId);
            s.Property(x => x.CurrentManagerId).HasColumnName("current_manager_id").HasMaxLength(24);
            Json(s, x => x.Details, "details");
            s.HasMany(x => x.Managers).WithOne().HasForeignKey(AccountId).IsRequired();
            s.Ignore(x => x.Current);
        });
        model.Entity<Manager>(m =>
        {
            m.ToTable("managers");
            m.Property<long>(AccountId).HasColumnName("account_id");
            m.Property(x => x.Id).HasColumnName("id").HasMaxLength(24);
            m.HasKey(AccountId, nameof(Manager.Id));
            m.Property(x => x.Slot).HasColumnName("slot");
            m.HasIndex(AccountId, nameof(Manager.Slot)).IsUnique();
            m.Property(x => x.Name).HasColumnName("name");
            m.Property(x => x.TeamId).HasColumnName("team_id");
            m.Property(x => x.Ep).HasColumnName("ep");
            m.Property(x => x.Level).HasColumnName("level");
            m.Property(x => x.Exp).HasColumnName("exp");
            m.Property(x => x.AppointedAt).HasColumnName("appointed_at");
            m.Property(x => x.DeletedAt).HasColumnName("deleted_at");
            Json(m, x => x.Club, "club");
            Json(m, x => x.Tactics, "tactics");
            Json(m, x => x.Details, "details");
            m.HasMany(x => x.Cards).WithOne().HasForeignKey(AccountId, ManagerId).IsRequired();
            m.Ignore(x => x.IsActive).Ignore(x => x.PlayerLimit);
        });
        model.Entity<Card>(c =>
        {
            c.ToTable("cards");
            c.Property<long>(AccountId).HasColumnName("account_id");
            c.Property<string>(ManagerId).HasColumnName("manager_id").HasMaxLength(24);
            c.Property(x => x.Id).HasColumnName("id").HasMaxLength(24);
            c.HasKey(AccountId, ManagerId, nameof(Card.Id));
            c.Property<int>(Order).HasColumnName("order");
            c.Property(x => x.Spid).HasColumnName("spid");
            c.Property(x => x.Grade).HasColumnName("grade");
            c.Property(x => x.SecondTeam).HasColumnName("second_team");
            c.Property(x => x.Level).HasColumnName("level");
            c.Property(x => x.Exp).HasColumnName("exp");
            c.Property(x => x.Jersey).HasColumnName("jersey");
            c.Property(x => x.JerseyName).HasColumnName("jersey_name");
            Json(c, x => x.Details, "details");
        });
    }

    /// <summary>A part of the save as one jsonb value. It counts as changed when its text would differ.</summary>
    private static void Json<TEntity, T>(EntityTypeBuilder<TEntity> entity, Expression<Func<TEntity, T>> part, string column)
        where TEntity : class where T : class => entity.Property(part).HasColumnName(column).HasColumnType("jsonb").HasConversion(
            v => Write(v), text => Read<T>(text),
            new ValueComparer<T>((a, b) => Write(a) == Write(b), v => Write(v).GetHashCode(), v => Read<T>(Write(v))));

    private static string Write<T>(T value) => JsonSerializer.Serialize(value, SaveJson.Options);
    private static T Read<T>(string text) => JsonSerializer.Deserialize<T>(text, SaveJson.Options)!;
}
