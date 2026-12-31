using Aurum.App.Infrastructure.Data.Entities.Explanations;
using Aurum.App.Infrastructure.Data.Entities.Logging;
using Aurum.App.Infrastructure.Data.Entities.Macro;
using Aurum.App.Infrastructure.Data.Entities.News;
using Aurum.App.Infrastructure.Data.Entities.Pricing;
using Aurum.App.Infrastructure.Data.Entities.Users;
using Aurum.App.SharedKernel.Constants;
using Aurum.App.SharedKernel.Entities;
using Microsoft.EntityFrameworkCore;

namespace Aurum.App.Infrastructure.Data;

public class AurumDbContext(DbContextOptions<AurumDbContext> options, TimeProvider clock) : DbContext(options)
{
    public DbSet<PriceTick> PriceTicks => Set<PriceTick>();
    public DbSet<PriceEvent> PriceEvents => Set<PriceEvent>();
    public DbSet<PriceMove> PriceMoves => Set<PriceMove>();
    public DbSet<Explanation> Explanations => Set<Explanation>();
    public DbSet<ExplanationFactor> ExplanationFactors => Set<ExplanationFactor>();
    public DbSet<ExplanationSource> ExplanationSources => Set<ExplanationSource>();
    public DbSet<PriceSource> PriceSources => Set<PriceSource>();
    public DbSet<ApiQuotaWindow> ApiQuotaWindows => Set<ApiQuotaWindow>();
    public DbSet<MacroSeries> MacroSeries => Set<MacroSeries>();
    public DbSet<MacroObservation> MacroObservations => Set<MacroObservation>();
    public DbSet<MacroRelease> MacroReleases => Set<MacroRelease>();
    public DbSet<AppLog> AppLogs => Set<AppLog>();
    public DbSet<NewsArticle> NewsArticles => Set<NewsArticle>();
    public DbSet<User> Users => Set<User>();
    public DbSet<UserProfile> UserProfiles => Set<UserProfile>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.HasPostgresExtension("timescaledb");
        b.HasPostgresExtension("vector");

        b.Entity<PriceSource>(e =>
        {
            e.ToTable("price_sources");
            e.HasKey(x => x.Code);
            e.Property(x => x.Code).HasMaxLength(64);
            e.Property(x => x.DisplayName).HasMaxLength(128).IsRequired();
            e.Property(x => x.LastFailureReason).HasMaxLength(512);
        });

        b.Entity<PriceTick>(e =>
        {
            e.ToTable("price_ticks");

            // Partitioning column first: TimescaleDB requires every unique index to include it.
            e.HasKey(x => new { x.ObservedAt, x.Id });
            e.Property(x => x.Id).ValueGeneratedOnAdd();

            e.Property(x => x.Symbol).HasMaxLength(16).IsRequired();
            e.Property(x => x.SourceCode).HasMaxLength(64).IsRequired();

            // Exact decimals, so deltas are reproducible. Room for JPY pairs later.
            e.Property(x => x.Bid).HasPrecision(18, 4);
            e.Property(x => x.Ask).HasPrecision(18, 4);
            e.Property(x => x.Mid).HasPrecision(18, 4);

            // The delta engine's read pattern (Phase 1): latest N for one symbol, newest first.
            e.HasIndex(x => new { x.Symbol, x.ObservedAt }).IsDescending(false, true);

            e.HasOne(x => x.Source)
                .WithMany()
                .HasForeignKey(x => x.SourceCode)
                .OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<PriceEvent>(e =>
        {
            e.ToTable("price_events");
            e.Property(x => x.Symbol).HasMaxLength(16).IsRequired();
            e.Property(x => x.WindowCode).HasMaxLength(8).IsRequired();
            e.Property(x => x.Direction).HasMaxLength(8).IsRequired();
            e.Property(x => x.SourceCode).HasMaxLength(64).IsRequired();
            e.Property(x => x.BaselineSourceCode).HasMaxLength(64).IsRequired();
            e.Property(x => x.ThresholdProfile).HasMaxLength(64).IsRequired();
            e.Property(x => x.TriggeredRule).HasMaxLength(256).IsRequired();

            e.Property(x => x.StartMid).HasPrecision(18, 4);
            e.Property(x => x.EndMid).HasPrecision(18, 4);
            e.Property(x => x.DeltaAbsolute).HasPrecision(18, 4);
            e.Property(x => x.DeltaPercent).HasPrecision(18, 6);
            e.Property(x => x.VelocityPercentPerMinute).HasPrecision(18, 6);
            e.Property(x => x.Volatility).HasPrecision(18, 6);

            // The duplicate safety net's ON CONFLICT, and the cooldown's range read (D-18).
            e.HasIndex(x => new { x.Symbol, x.WindowCode, x.WindowEndedAt }).IsUnique();

            e.HasOne<PriceSource>()
                .WithMany()
                .HasForeignKey(x => x.SourceCode)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne<PriceSource>()
                .WithMany()
                .HasForeignKey(x => x.BaselineSourceCode)
                .OnDelete(DeleteBehavior.Restrict);
            // Nullable: rows saved before moves existed have none (D-32).
            e.HasOne<PriceMove>()
                .WithMany()
                .HasForeignKey(x => x.MoveId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<PriceMove>(e =>
        {
            e.ToTable("price_moves");
            e.Property(x => x.Symbol).HasMaxLength(16).IsRequired();
            e.Property(x => x.Direction).HasMaxLength(8).IsRequired();
        });

        b.Entity<Explanation>(e =>
        {
            e.ToTable("explanations");
            e.Property(x => x.Status).HasMaxLength(ExplanationStatus.MaxLength).IsRequired();
            e.Property(x => x.Model).HasMaxLength(128);
            e.Property(x => x.ModelDigest).HasMaxLength(128);
            e.Property(x => x.OllamaVersion).HasMaxLength(32);
            e.Property(x => x.ExplainPromptVersion).HasMaxLength(16);
            e.Property(x => x.CheckPromptVersion).HasMaxLength(16);
            // One explanation per move, enforced by the database, not only by code (D-32).
            e.HasIndex(x => x.MoveId).IsUnique();
            e.HasOne<PriceMove>()
                .WithMany()
                .HasForeignKey(x => x.MoveId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<ExplanationFactor>(e =>
        {
            e.ToTable("explanation_factors");
            e.Property(x => x.Cause).HasMaxLength(32).IsRequired();
            e.HasIndex(x => new { x.ExplanationId, x.Cause }).IsUnique();
            // No explanation has two main causes. The code makes sure there is one.
            e.HasIndex(x => x.ExplanationId).IsUnique().HasFilter("\"IsMain\"")
                .HasDatabaseName("IX_explanation_factors_ExplanationId_IsMain");
            e.HasOne<Explanation>()
                .WithMany()
                .HasForeignKey(x => x.ExplanationId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<ExplanationSource>(e =>
        {
            e.ToTable("explanation_sources");
            e.HasIndex(x => new { x.ExplanationId, x.NewsArticleId }).IsUnique();
            e.HasOne<Explanation>()
                .WithMany()
                .HasForeignKey(x => x.ExplanationId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne<NewsArticle>()
                .WithMany()
                .HasForeignKey(x => x.NewsArticleId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<ApiQuotaWindow>(e =>
        {
            e.ToTable("api_quota_windows");
            e.Property(x => x.SourceCode).HasMaxLength(64).IsRequired();
            e.Property(x => x.PeriodKey).HasMaxLength(64).IsRequired();

            // One counter per source per period; the governor's ON CONFLICT depends on it.
            e.HasIndex(x => new { x.SourceCode, x.PeriodKey }).IsUnique();
        });

        b.Entity<AppLog>(e =>
        {
            e.ToTable("app_logs");
            e.Property(x => x.LogType).HasMaxLength(AppLogColumnLengths.MaxLogTypeLength).IsRequired();
            e.Property(x => x.Level).HasMaxLength(AppLogColumnLengths.MaxLevelLength).IsRequired();
            e.Property(x => x.Action).HasMaxLength(AppLogColumnLengths.MaxActionLength).IsRequired();
            e.Property(x => x.Details).HasMaxLength(AppLogColumnLengths.MaxDetailsLength);
            e.Property(x => x.ExceptionType).HasMaxLength(AppLogColumnLengths.MaxExceptionTypeLength);
            e.Property(x => x.StackTrace).HasMaxLength(AppLogColumnLengths.MaxStackTraceLength);
            e.Property(x => x.UserId).HasMaxLength(AppLogColumnLengths.MaxUserIdLength);
            e.Property(x => x.TenantId).HasMaxLength(AppLogColumnLengths.MaxTenantIdLength);
            e.Property(x => x.IpAddress).HasMaxLength(AppLogColumnLengths.MaxIpAddressLength);
            e.Property(x => x.UserAgent).HasMaxLength(AppLogColumnLengths.MaxUserAgentLength);
            e.Property(x => x.RequestPath).HasMaxLength(AppLogColumnLengths.MaxRequestPathLength);
            e.Property(x => x.HttpMethod).HasMaxLength(AppLogColumnLengths.MaxHttpMethodLength);
            e.Property(x => x.CorrelationId).HasMaxLength(AppLogColumnLengths.MaxCorrelationIdLength);
            e.Property(x => x.Source).HasMaxLength(AppLogColumnLengths.MaxSourceLength);

            // The two reads: by time, and by request. Nothing reads by user or action.
            e.HasIndex(x => x.CreatedAt).IsDescending();
            e.HasIndex(x => x.CorrelationId);
        });

        b.Entity<MacroSeries>(e =>
        {
            e.ToTable("macro_series");
            e.Property(x => x.Code).HasMaxLength(64).IsRequired();
            e.Property(x => x.Provider).HasMaxLength(32).IsRequired();
            e.Property(x => x.Title).HasMaxLength(256).IsRequired();
            e.Property(x => x.Units).HasMaxLength(64);
            e.Property(x => x.Frequency).HasMaxLength(32);
            e.HasIndex(x => new { x.Provider, x.Code }).IsUnique();
        });

        b.Entity<MacroObservation>(e =>
        {
            e.ToTable("macro_observations");
            e.Property(x => x.Value).HasPrecision(18, 6);
            e.HasIndex(x => new { x.MacroSeriesId, x.ObservedOn }).IsUnique();
            e.HasOne(x => x.Series)
                .WithMany(x => x.Observations)
                .HasForeignKey(x => x.MacroSeriesId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<MacroRelease>(e =>
        {
            e.ToTable("macro_releases");
            e.Property(x => x.ReleaseCode).HasMaxLength(32).IsRequired();
            // Each pass re-reads FRED's dates; this stops a date being stored twice.
            e.HasIndex(x => new { x.ReleaseCode, x.ScheduledAt }).IsUnique();
        });

        b.Entity<NewsArticle>(e =>
        {
            e.ToTable("news_articles");
            e.Property(x => x.Source).HasMaxLength(NewsArticleConstants.MaxSourceLength).IsRequired();
            e.Property(x => x.Title).HasMaxLength(NewsArticleConstants.MaxTitleLength).IsRequired();
            e.Property(x => x.Url).HasMaxLength(NewsArticleConstants.MaxUrlLength).IsRequired();
            e.Property(x => x.Extract).HasMaxLength(NewsArticleConstants.MaxExtractLength);
            // The only duplicate check. Unique across feeds, so a story two feeds share is kept once.
            e.HasIndex(x => x.Url).IsUnique();
            // Item 6 searches a time range before a move.
            e.HasIndex(x => x.PublishedAt);
        });

        b.Entity<User>(e =>
        {
            e.ToTable("users");
            e.Property(x => x.UserName).HasMaxLength(UserConstants.MaxUserNameLength).IsRequired();
            e.Property(x => x.NormalizedUserName).HasMaxLength(UserConstants.MaxUserNameLength).IsRequired();
            e.Property(x => x.PasswordHash).HasMaxLength(UserConstants.MaxPasswordHashLength).IsRequired();
            e.Property(x => x.Role).HasMaxLength(UserConstants.MaxRoleLength).IsRequired();
            e.Property(x => x.Status).HasMaxLength(UserConstants.MaxStatusLength).IsRequired();
            // The duplicate check, and the sign-in lookup. A register that loses a race gets a
            // unique violation here, not a second account.
            e.HasIndex(x => x.NormalizedUserName).IsUnique();
        });

        b.Entity<UserProfile>(e =>
        {
            e.ToTable("user_profiles");
            e.HasKey(x => x.UserId);
            e.Property(x => x.FirstName).HasMaxLength(UserConstants.MaxProfileNameLength).IsRequired();
            e.Property(x => x.LastName).HasMaxLength(UserConstants.MaxProfileNameLength).IsRequired();
            e.Property(x => x.DisplayName).HasMaxLength(UserConstants.MaxProfileNameLength);
            e.Property(x => x.Email).HasMaxLength(UserConstants.MaxEmailLength);
            e.HasOne<User>()
                .WithOne(x => x.Profile)
                .HasForeignKey<UserProfile>(x => x.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        ApplyAuditFields();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken ct = default)
    {
        ApplyAuditFields();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, ct);
    }

    /// <summary>
    /// Stamps new rows with the save time, unless the repository already set <c>CreatedAt</c>:
    /// <c>AppLogRepository</c> sets the time of the log call, which the drain saves later.
    /// </summary>
    private void ApplyAuditFields()
    {
        var now = clock.GetUtcNow();
        foreach (var entry in ChangeTracker.Entries<AuditableEntity>())
        {
            switch (entry.State)
            {
                case EntityState.Added:
                    if (entry.Entity.CreatedAt == default)
                    {
                        entry.Entity.CreatedAt = now;
                    }

                    entry.Entity.UpdatedAt = entry.Entity.CreatedAt;
                    break;
                case EntityState.Modified:
                    entry.Property(nameof(AuditableEntity.CreatedAt)).IsModified = false;
                    entry.Entity.UpdatedAt = now;
                    break;
            }
        }
    }
}
