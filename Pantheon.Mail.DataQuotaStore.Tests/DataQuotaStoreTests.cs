using Microsoft.EntityFrameworkCore;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Pantheon.AspNet;
using Pantheon.Mail;
using Pantheon.Mail.DataQuotaStore;
using Xunit;

namespace Pantheon.Mail.DataQuotaStore.Tests;

public sealed class DataQuotaStoreTests
{
    [Theory]
    [InlineData(0, null)]
    [InlineData(null, 0)]
    [InlineData(0, 0)]
    public async Task ZeroLimitDeniesReservationWithoutDatabaseAccess(
        int? dailyLimit,
        int? monthlyLimit)
    {
        await using var dbContext = CreateDbContext();
        var store = new DataQuotaStore(dbContext);

        var isReserved = await store.TryReserveAsync("Resend", dailyLimit, monthlyLimit);

        Assert.False(isReserved);
    }

    [Theory]
    [InlineData(-1, null, "dailyLimit")]
    [InlineData(null, -1, "monthlyLimit")]
    public async Task NegativeLimitIsRejected(
        int? dailyLimit,
        int? monthlyLimit,
        string parameterName)
    {
        await using var dbContext = CreateDbContext();
        var store = new DataQuotaStore(dbContext);

        var exception = await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            () => store.TryReserveAsync("Resend", dailyLimit, monthlyLimit));

        Assert.Equal(parameterName, exception.ParamName);
    }

    [Fact]
    public async Task CancellationIsHonoredEvenWhenLimitIsZero()
    {
        await using var dbContext = CreateDbContext();
        var store = new DataQuotaStore(dbContext);
        using var cancellationSource = new CancellationTokenSource();
        cancellationSource.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => store.TryReserveAsync(
                "Resend",
                dailyLimit: 0,
                monthlyLimit: null,
                cancellationToken: cancellationSource.Token));
    }

    [Fact]
    public void DataQuotaContextMapsProviderKeyAndCounterTable()
    {
        using var dbContext = new DataQuotaDbContext(
            new DbContextOptionsBuilder<DataQuotaDbContext>()
                .UseSqlite("Data Source=:memory:")
                .Options);
        var entity = dbContext.Model.FindEntityType(typeof(EmailQuotaCounter));

        Assert.NotNull(entity);
        Assert.Equal("email_quota_counters", entity.GetTableName());
        Assert.Equal(
            nameof(EmailQuotaCounter.ProviderName),
            Assert.Single(entity.FindPrimaryKey()!.Properties).Name);
    }

    [Fact]
    public void DataQuotaStoreModuleRegistersScopedStoreAndDependsOnMailModule()
    {
        var builder = ModularWebApplication.CreateBuilder([]);
        var module = new DataQuotaStoreModule();
        module.ConfigureBuilder(builder);
        builder.Services.AddDbContext<DataQuotaDbContext>();

        using var services = builder.Services.BuildServiceProvider();
        using var scope = services.CreateScope();

        Assert.IsType<DataQuotaStore>(
            scope.ServiceProvider.GetRequiredService<IEmailQuotaStore>());
        Assert.Contains(typeof(MailModule), module.Dependencies);
    }

    [Fact]
    public async Task ReservationsRespectDailyAndMonthlyLimitsAcrossUtcBoundaries()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var dbContext = new DataQuotaDbContext(
            new DbContextOptionsBuilder<DataQuotaDbContext>()
                .UseSqlite(connection)
                .Options);
        await dbContext.Database.EnsureCreatedAsync();
        var timeProvider = new TestTimeProvider(new DateTimeOffset(2026, 1, 31, 23, 30, 0, TimeSpan.Zero));
        var store = new DataQuotaStore(dbContext, timeProvider);

        Assert.True(await store.TryReserveAsync("Resend", dailyLimit: 1, monthlyLimit: 2));
        Assert.False(await store.TryReserveAsync("Resend", dailyLimit: 1, monthlyLimit: 2));

        timeProvider.UtcNow = new DateTimeOffset(2026, 2, 1, 0, 30, 0, TimeSpan.Zero);
        Assert.True(await store.TryReserveAsync("Resend", dailyLimit: 1, monthlyLimit: 2));
        Assert.False(await store.TryReserveAsync("Resend", dailyLimit: 1, monthlyLimit: 2));

        timeProvider.UtcNow = new DateTimeOffset(2026, 3, 1, 0, 30, 0, TimeSpan.Zero);
        Assert.True(await store.TryReserveAsync("Resend", dailyLimit: 1, monthlyLimit: 2));
    }

    private static DataQuotaDbContext CreateDbContext() =>
        new(new DbContextOptionsBuilder<DataQuotaDbContext>().Options);

    private sealed class TestTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public DateTimeOffset UtcNow { get; set; } = utcNow;

        public override DateTimeOffset GetUtcNow() => UtcNow;
    }
}
