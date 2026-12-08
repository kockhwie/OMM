using System.Security.Claims;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.EntityFrameworkCore;
using OMM.Public.Data;
using OMM.Public.Data.Entities;
using OMM.Public.Models;
using OMM.Public.Services;

namespace OMM.Integration.Tests;

public sealed class PublicNotificationTests
{
    [Fact]
    public async Task Generation_is_deterministic_and_persisted()
    {
        await using var fixture = await Fixture.CreateAsync("user-1");
        await fixture.AddPositionAsync("user-1", DateOnly.FromDateTime(DateTime.UtcNow.AddDays(7)));
        var service = fixture.CreateService();

        await service.GenerateAsync(TestContext.Current.CancellationToken);
        await service.GenerateAsync(TestContext.Current.CancellationToken);

        Assert.Single(await service.GetAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Read_and_dismiss_state_survive_reload_and_are_scoped()
    {
        await using var fixture = await Fixture.CreateAsync("user-1");
        await fixture.AddPositionAsync("user-1", DateOnly.FromDateTime(DateTime.UtcNow.AddDays(7)));
        var service = fixture.CreateService();
        await service.GenerateAsync(TestContext.Current.CancellationToken);
        var id = (await service.GetAsync(TestContext.Current.CancellationToken)).Single().Id;

        Assert.True(await service.MarkReadAsync(id, TestContext.Current.CancellationToken));
        Assert.True((await service.GetAsync(TestContext.Current.CancellationToken)).Single().Read);
        Assert.True(await service.DismissAsync(id, TestContext.Current.CancellationToken));
        Assert.Empty(await service.GetAsync(TestContext.Current.CancellationToken));

        await fixture.SetUserAsync("user-2");
        Assert.False(await service.MarkReadAsync(id, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Generation_creates_decision_notifications_when_due_and_open()
    {
        await using var fixture = await Fixture.CreateAsync("user-1");
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        await fixture.AddDecisionPathwayAsync("user-1", today.AddDays(3), OMM.Shared.DecisionSupport.DecisionPathwayStatus.Open, "MAYBANK");
        var service = fixture.CreateService();

        await service.GenerateAsync(TestContext.Current.CancellationToken);

        var notifs = await service.GetAsync(TestContext.Current.CancellationToken);
        var decisionNotif = Assert.Single(notifs);
        Assert.Equal("decision", decisionNotif.Type);
        Assert.Contains("MAYBANK", decisionNotif.Body);
        Assert.Contains("Decision review due soon", decisionNotif.Title);
    }

    [Fact]
    public async Task Generation_respects_decision_notification_preference_toggle()
    {
        await using var fixture = await Fixture.CreateAsync("user-1");
        await fixture.SetProfileNotificationPreferencesAsync("user-1", notifyDecisionReview: false);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        await fixture.AddDecisionPathwayAsync("user-1", today.AddDays(3), OMM.Shared.DecisionSupport.DecisionPathwayStatus.Open, "MAYBANK");
        var service = fixture.CreateService();

        await service.GenerateAsync(TestContext.Current.CancellationToken);

        var notifs = await service.GetAsync(TestContext.Current.CancellationToken);
        Assert.Empty(notifs);
    }

    private sealed class Fixture : IAsyncDisposable
    {
        private readonly DbContextOptions<ApplicationDbContext> options;
        private readonly TestAuth auth;
        private Fixture(DbContextOptions<ApplicationDbContext> options, TestAuth auth) { this.options = options; this.auth = auth; }

        public static async Task<Fixture> CreateAsync(string userId)
        {
            var options = new DbContextOptionsBuilder<ApplicationDbContext>().UseInMemoryDatabase($"notification-tests-{Guid.NewGuid():N}").Options;
            await using var db = new ApplicationDbContext(options);
            await db.Database.EnsureCreatedAsync();
            db.Users.AddRange(
                new ApplicationUser { Id = userId, UserName = $"{userId}@example.com", Email = $"{userId}@example.com" },
                new ApplicationUser { Id = "user-2", UserName = "user-2@example.com", Email = "user-2@example.com" });
            await db.SaveChangesAsync();
            return new Fixture(options, new TestAuth(new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, userId)], "Test"))));
        }

        public async Task AddPositionAsync(string userId, DateOnly maturityDate)
        {
            await using var db = new ApplicationDbContext(options);
            var mine = new MineEntity { UserId = userId, Name = "Mine", Category = MineCategory.Investments, Type = MineType.Stocks, CurrencyId = 1, Status = "active", UpdatedOn = DateOnly.FromDateTime(DateTime.UtcNow), CreatedAt = DateTimeOffset.UtcNow };
            db.Mines.Add(mine);
            await db.SaveChangesAsync();
            db.MinePositions.Add(new MinePositionEntity { UserId = userId, MineId = mine.Id, Label = "Fixed deposit", PositionType = PositionType.FixedDeposit, MaturityDate = maturityDate, CreatedAt = DateTimeOffset.UtcNow });
            await db.SaveChangesAsync();
        }

        public async Task AddDecisionPathwayAsync(string userId, DateOnly reviewDate, string status, string stockCode)
        {
            await using var db = new ApplicationDbContext(options);
            db.DecisionPathways.Add(new OMM.Shared.DecisionSupport.DecisionPathwayRecord
            {
                UserId = userId,
                SignalId = "sig-1",
                SignalTitle = $"{stockCode} Price Drop",
                StockCode = stockCode,
                ReviewDate = reviewDate,
                Status = status,
                CreatedAt = DateTimeOffset.UtcNow
            });
            await db.SaveChangesAsync();
        }

        public async Task SetProfileNotificationPreferencesAsync(string userId, bool notifyDecisionReview = true, bool notifyFdMaturity = true)
        {
            await using var db = new ApplicationDbContext(options);
            var profile = await db.MinerProfiles.FirstOrDefaultAsync(p => p.UserId == userId);
            if (profile == null)
            {
                profile = new MinerProfileEntity
                {
                    UserId = userId,
                    Email = $"{userId}@example.com",
                    CreatedAt = DateTimeOffset.UtcNow,
                    NotifyDecisionReview = notifyDecisionReview,
                    NotifyFdMaturity = notifyFdMaturity
                };
                db.MinerProfiles.Add(profile);
            }
            else
            {
                profile.NotifyDecisionReview = notifyDecisionReview;
                profile.NotifyFdMaturity = notifyFdMaturity;
            }
            await db.SaveChangesAsync();
        }

        public INotificationService CreateService() => new NotificationService(new Factory(options), auth);
        public Task SetUserAsync(string userId) { auth.SetUser(new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, userId)], "Test"))); return Task.CompletedTask; }
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    private sealed class Factory(DbContextOptions<ApplicationDbContext> options) : IDbContextFactory<ApplicationDbContext>
    {
        public ApplicationDbContext CreateDbContext() => new(options);
        public Task<ApplicationDbContext> CreateDbContextAsync(CancellationToken cancellationToken = default) => Task.FromResult(new ApplicationDbContext(options));
    }

    private sealed class TestAuth(ClaimsPrincipal initialUser) : AuthenticationStateProvider
    {
        private ClaimsPrincipal user = initialUser;
        public override Task<AuthenticationState> GetAuthenticationStateAsync() => Task.FromResult(new AuthenticationState(user));
        public void SetUser(ClaimsPrincipal next) => user = next;
    }
}
