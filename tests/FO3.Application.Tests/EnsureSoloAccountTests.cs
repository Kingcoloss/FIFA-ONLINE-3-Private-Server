using FO3.Application.Abstractions;
using FO3.Application.Accounts;
using FO3.Domain.Accounts;

namespace FO3.Application.Tests;

public sealed class EnsureSoloAccountTests
{
    private sealed class Accounts : IAccountRepository
    {
        public List<Account> All { get; } = [];
        public Task<Account> SoloAsync(CancellationToken ct = default) => Task.FromResult(All.Single());
        public Task<bool> AnyAsync(CancellationToken ct = default) => Task.FromResult(All.Count > 0);
        public Task AddAsync(Account account, CancellationToken ct = default)
        {
            All.Add(account);
            return Task.CompletedTask;
        }
    }

    private sealed class Clock : IClock
    {
        public DateTimeOffset UtcNow { get; } = new(2026, 12, 26, 10, 0, 0, TimeSpan.Zero);
    }

    private readonly Accounts _accounts = new();
    private readonly Clock _clock = new();

    [Fact]
    public async Task Solo_gets_its_account_at_the_first_start_only()
    {
        var ensure = new EnsureSoloAccount(_accounts, _clock);
        Assert.True(await ensure.RunAsync(DeployMode.Solo));
        Assert.False(await ensure.RunAsync(DeployMode.Solo));
        var account = Assert.Single(_accounts.All);
        Assert.Equal(EnsureSoloAccount.AccountName, account.Name);
        Assert.Equal(_clock.UtcNow, account.CreatedAt);
    }

    [Fact]
    public async Task Private_gets_no_account()
    {
        Assert.False(await new EnsureSoloAccount(_accounts, _clock).RunAsync(DeployMode.Private));
        Assert.Empty(_accounts.All);
    }
}
