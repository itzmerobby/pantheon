using System.Data;
using System.Data.Common;
using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.Extensions.DependencyInjection;
using Pantheon.Mail;

namespace Pantheon.Mail.DataQuotaStore
{
    /// <summary>
    /// Persistent email quota counters, partitioned by UTC day and month.
    /// </summary>
    public sealed class EmailQuotaCounter
    {
        /// <summary>Gets or sets the provider key.</summary>
        public string ProviderName { get; set; } = "";

        /// <summary>Gets or sets the UTC day represented by <see cref="DayCount"/>.</summary>
        public string DayKey { get; set; } = "";

        /// <summary>Gets or sets the number of reservations for <see cref="DayKey"/>.</summary>
        public int DayCount { get; set; }

        /// <summary>Gets or sets the UTC month represented by <see cref="MonthCount"/>.</summary>
        public string MonthKey { get; set; } = "";

        /// <summary>Gets or sets the number of reservations for <see cref="MonthKey"/>.</summary>
        public int MonthCount { get; set; }
    }

    /// <summary>
    /// The EF Core context used by the email quota store.
    /// </summary>
    public sealed class DataQuotaDbContext : DbContext
    {
        /// <summary>Creates a context for quota counter persistence.</summary>
        public DataQuotaDbContext(DbContextOptions<DataQuotaDbContext> options)
            : base(options)
        {
        }

        /// <summary>Gets the persisted provider quota counters.</summary>
        public DbSet<EmailQuotaCounter> EmailQuotaCounters => Set<EmailQuotaCounter>();

        /// <inheritdoc />
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.ApplyConfiguration(new EmailQuotaCounterConfiguration());
        }
    }

    internal sealed class EmailQuotaCounterConfiguration : IEntityTypeConfiguration<EmailQuotaCounter>
    {
        public void Configure(EntityTypeBuilder<EmailQuotaCounter> builder)
        {
            builder.ToTable("email_quota_counters");
            builder.HasKey(counter => counter.ProviderName);
            builder.Property(counter => counter.ProviderName)
                .HasColumnName("provider_name")
                .HasMaxLength(200);
            builder.Property(counter => counter.DayKey).HasColumnName("day_key");
            builder.Property(counter => counter.DayCount).HasColumnName("day_count");
            builder.Property(counter => counter.MonthKey).HasColumnName("month_key");
            builder.Property(counter => counter.MonthCount).HasColumnName("month_count");
        }
    }

    /// <summary>
    /// Registers the EF Core email quota store using an already configured
    /// <see cref="DataQuotaDbContext"/>.
    /// </summary>
    public sealed class DataQuotaStoreModule : IModule<IApplication, IApplicationBuilder<IApplication>>
    {
        /// <inheritdoc />
        public Type[] Dependencies => [typeof(MailModule)];

        /// <inheritdoc />
        public void ConfigureBuilder(IApplicationBuilder<IApplication> builder)
        {
            ArgumentNullException.ThrowIfNull(builder);
            builder.Services.AddScoped<IEmailQuotaStore, DataQuotaStore>();
        }

        /// <inheritdoc />
        public void ConfigureApplication(IApplication app)
        {
        }
    }

    /// <summary>
    /// Reserves quota using a serializable EF Core relational transaction.
    /// </summary>
    public sealed class DataQuotaStore : IEmailQuotaStore
    {
        private const int MaximumAttempts = 5;

        private readonly DataQuotaDbContext dbContext;
        private readonly TimeProvider timeProvider;

        /// <summary>Creates a quota store over the supplied data quota context.</summary>
        public DataQuotaStore(DataQuotaDbContext dbContext, TimeProvider? timeProvider = null)
        {
            this.dbContext = dbContext;
            this.timeProvider = timeProvider ?? TimeProvider.System;
        }

        /// <inheritdoc />
        public async Task<bool> TryReserveAsync(
            string providerName,
            int? dailyLimit,
            int? monthlyLimit,
            CancellationToken cancellationToken = default)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(providerName);
            ValidateLimit(dailyLimit, nameof(dailyLimit));
            ValidateLimit(monthlyLimit, nameof(monthlyLimit));
            cancellationToken.ThrowIfCancellationRequested();

            if (dailyLimit == 0 || monthlyLimit == 0)
            {
                return false;
            }

            for (var attempt = 1; attempt <= MaximumAttempts; attempt++)
            {
                try
                {
                    return await TryReserveInTransactionAsync(
                        providerName,
                        dailyLimit,
                        monthlyLimit,
                        cancellationToken);
                }
                catch (DbUpdateException) when (attempt < MaximumAttempts)
                {
                    dbContext.ChangeTracker.Clear();
                    await DelayBeforeRetryAsync(attempt, cancellationToken);
                }
                catch (DbException) when (attempt < MaximumAttempts)
                {
                    dbContext.ChangeTracker.Clear();
                    await DelayBeforeRetryAsync(attempt, cancellationToken);
                }
            }

            throw new InvalidOperationException("The email quota reservation retry loop ended unexpectedly.");
        }

        private async Task<bool> TryReserveInTransactionAsync(
            string providerName,
            int? dailyLimit,
            int? monthlyLimit,
            CancellationToken cancellationToken)
        {
            await using var transaction = await dbContext.Database.BeginTransactionAsync(
                IsolationLevel.Serializable,
                cancellationToken);

            var nowUtc = timeProvider.GetUtcNow().UtcDateTime;
            var dayKey = nowUtc.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            var monthKey = nowUtc.ToString("yyyy-MM", CultureInfo.InvariantCulture);
            var counter = await dbContext.EmailQuotaCounters.SingleOrDefaultAsync(
                entry => entry.ProviderName == providerName,
                cancellationToken);

            if (counter is null)
            {
                dbContext.EmailQuotaCounters.Add(new EmailQuotaCounter
                {
                    ProviderName = providerName,
                    DayKey = dayKey,
                    DayCount = 1,
                    MonthKey = monthKey,
                    MonthCount = 1
                });
            }
            else
            {
                if (counter.DayKey == dayKey && dailyLimit is not null && counter.DayCount >= dailyLimit)
                {
                    await transaction.RollbackAsync(cancellationToken);
                    return false;
                }

                if (counter.MonthKey == monthKey && monthlyLimit is not null && counter.MonthCount >= monthlyLimit)
                {
                    await transaction.RollbackAsync(cancellationToken);
                    return false;
                }

                counter.DayCount = counter.DayKey == dayKey ? counter.DayCount + 1 : 1;
                counter.DayKey = dayKey;
                counter.MonthCount = counter.MonthKey == monthKey ? counter.MonthCount + 1 : 1;
                counter.MonthKey = monthKey;
            }

            await dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return true;
        }

        private static void ValidateLimit(int? limit, string parameterName)
        {
            if (limit < 0)
            {
                throw new ArgumentOutOfRangeException(parameterName, "Quota limits cannot be negative.");
            }
        }

        private static Task DelayBeforeRetryAsync(int attempt, CancellationToken cancellationToken) =>
            Task.Delay(TimeSpan.FromMilliseconds(attempt * 10), cancellationToken);
    }
}
