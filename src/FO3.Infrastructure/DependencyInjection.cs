using FO3.Application.Abstractions;
using FO3.Application.Accounts;
using FO3.Application.Saves;
using FO3.Infrastructure.Persistence;
using FO3.Infrastructure.Time;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FO3.Infrastructure;

public static class DependencyInjection
{
    /// <summary>The adapters behind the Application's ports, on PostgreSQL.</summary>
    public static IServiceCollection AddFo3Infrastructure(this IServiceCollection services, string connectionString) =>
        services
            .AddDbContext<Fo3DbContext>(o => o.UseNpgsql(connectionString))
            .AddScoped<IAccountRepository, AccountRepository>()
            .AddScoped<ISessionRepository, SessionRepository>()
            .AddScoped<ISaveStore, SaveStore>()
            .AddSingleton<IClock, SystemClock>();
}
