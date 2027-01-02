using Aurum.App.DTOs.Prices;
using Aurum.App.Infrastructure.Data;
using Aurum.App.Infrastructure.Data.Repositories;
using Aurum.App.Infrastructure.Data.Repositories.Explanations;
using Aurum.App.Infrastructure.Data.Repositories.Logging;
using Aurum.App.Infrastructure.Data.Repositories.Macro;
using Aurum.App.Infrastructure.Data.Repositories.News;
using Aurum.App.Infrastructure.Data.Repositories.PastMoves;
using Aurum.App.Infrastructure.Data.Repositories.Prices;
using Aurum.App.Infrastructure.Data.Repositories.Quota;
using Aurum.App.Infrastructure.Data.Repositories.Users;
using DotNet.Testcontainers.Builders;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.PostgreSql;

namespace Aurum.Api.Tests.Infrastructure;

/// <summary>
/// The same TimescaleDB image compose runs, migrated once per test collection. Not an in-memory
/// provider: hypertables and vector columns would not be tested at all.
/// </summary>
public class PostgresFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("timescale/timescaledb-ha:pg17.10-ts2.29.1@sha256:dec91a38dbd004764365e8a94e4d5a23e590518b798e9ec4fbe834eaeefcc8e3")
        .WithDatabase("aurum_test")
        .WithUsername("aurum")
        .WithPassword("aurum")
        // Over TCP, not the socket: the image's temporary bootstrap server answers on the socket
        // only, then shuts down mid-setup ("terminating connection due to administrator command").
        .WithWaitStrategy(Wait.ForUnixContainer().UntilCommandIsCompleted("psql -h 127.0.0.1 -U aurum -d aurum_test -c 'SELECT 1'"))
        .Build();

    public string ConnectionString => _container.GetConnectionString();

    /// <summary>
    /// The real time, cut to the whole minute. Stored ticks must be dated near it: the 30-day
    /// retention job on <c>price_ticks</c> runs on the server's real clock and drops older rows mid-test.
    /// </summary>
    public static DateTimeOffset RecentMinute
    {
        get
        {
            var now = DateTimeOffset.UtcNow;
            return new(now.Ticks - (now.Ticks % TimeSpan.TicksPerMinute), TimeSpan.Zero);
        }
    }

    public async Task InitializeAsync()
    {
        await _container.StartAsync();

        // The compose stack creates extensions from ops/db/init as superuser. Testcontainers
        // does not mount that, so do it here — same statements, same ordering guarantee.
        await ExecuteAsync("CREATE EXTENSION IF NOT EXISTS timescaledb; CREATE EXTENSION IF NOT EXISTS vector;");

        await using var db = CreateDbContext();
        await db.Database.MigrateAsync();
    }

    /// <summary>
    /// A context over the fixture's database. Pass <paramref name="clock"/> when the test needs
    /// EF-written audit stamps to agree with the clock the governor writes its own rows under.
    /// </summary>
    public AurumDbContext CreateDbContext(TimeProvider? clock = null, IInterceptor? interceptor = null)
    {
        var builder = new DbContextOptionsBuilder<AurumDbContext>()
            .UseNpgsql(ConnectionString);

        if (interceptor is not null)
        {
            builder.AddInterceptors(interceptor);
        }

        return new AurumDbContext(builder.Options, clock ?? TimeProvider.System);
    }

    /// <summary>
    /// A scope holding one context, <see cref="UnitOfWork"/> and every repository, as a piece of
    /// work in the app gets them. Arguments as for <see cref="CreateDbContext"/>.
    /// </summary>
    public AsyncServiceScope CreateScope(TimeProvider? clock = null, IInterceptor? interceptor = null) =>
        CreateScopeFactory(clock, interceptor).CreateAsyncScope();

    /// <summary>
    /// What <see cref="CreateScope"/> opens its scope from, for a singleton under test that opens
    /// its own scopes (the warm-ups, the poller). <paramref name="register"/> adds what the test
    /// needs besides the database, such as a fake feed.
    /// </summary>
    public IServiceScopeFactory CreateScopeFactory(
        TimeProvider? clock = null, IInterceptor? interceptor = null, Action<IServiceCollection>? register = null)
    {
        var services = new ServiceCollection();
        register?.Invoke(services);
        services.AddSingleton(clock ?? TimeProvider.System);
        AddDatabase(services, clock, interceptor);

        // The root provider holds nothing to dispose: everything is scoped and goes with the scope.
        return services.BuildServiceProvider(validateScopes: true).GetRequiredService<IServiceScopeFactory>();
    }

    /// <summary>
    /// Registers a scoped context over this database, <see cref="UnitOfWork"/> and every
    /// repository, for a test that builds its own container. Arguments as for <see cref="CreateDbContext"/>.
    /// </summary>
    public void AddDatabase(IServiceCollection services, TimeProvider? clock = null, IInterceptor? interceptor = null)
    {
        services.AddScoped(_ => CreateDbContext(clock, interceptor));
        services.AddScoped<IUnitOfWork, UnitOfWork>();
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<IPriceTickRepository, PriceTickRepository>();
        services.AddScoped<IPriceEventRepository, PriceEventRepository>();
        services.AddScoped<IPriceSourceRepository, PriceSourceRepository>();
        services.AddScoped<IMoveEmbeddingRepository, MoveEmbeddingRepository>();
        services.AddScoped<IMacroRepository, MacroRepository>();
        services.AddScoped<IPriceMoveRepository, PriceMoveRepository>();
        services.AddScoped<IExplanationRepository, ExplanationRepository>();
        services.AddScoped<IQuotaWindowRepository, QuotaWindowRepository>();
        services.AddScoped<INewsArticleRepository, NewsArticleRepository>();
        services.AddScoped<IAppLogRepository, AppLogRepository>();
    }

    /// <summary>Stores ticks with <c>ReceivedAt</c> equal to <c>ObservedAt</c>. Source codes must be seeded ones.</summary>
    public async Task SeedTicksAsync(
        params (string Symbol, DateTimeOffset ObservedAt, decimal Mid, string SourceCode)[] ticks)
    {
        await using var scope = CreateScope();

        scope.ServiceProvider.GetRequiredService<IPriceTickRepository>().AddRange(ticks
            .Select(t => new NewPriceTick(t.Symbol, t.ObservedAt, t.ObservedAt, t.Mid, null, null, t.SourceCode))
            .ToArray());

        await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync();
    }

    /// <summary>Deletes every row of each table, in the order given, so children go before parents.</summary>
    public async Task ClearAsync(params string[] tables)
    {
        // DELETE, not TRUNCATE ... CASCADE: a wrong order fails on the foreign key instead of
        // silently emptying a table the test didn't name.
        var sql = string.Join("; ", tables.Select(t => $"""DELETE FROM "{t}" """));

        await using var db = CreateDbContext();
        await db.Database.ExecuteSqlRawAsync(sql);
    }

    /// <summary>How many rows <paramref name="table"/> holds.</summary>
    public async Task<int> CountRowsAsync(string table)
    {
        // A table name can't be a parameter. Only tests pass it.
        var sql = $"""SELECT count(*)::int AS "Value" FROM "{table}" """;

        await using var db = CreateDbContext();
        return await db.Database.SqlQueryRaw<int>(sql).SingleAsync();
    }

    /// <summary>
    /// Rows of <paramref name="sql"/> as <typeparamref name="T"/>, for checking what a test can't
    /// read through a repository. A record's properties match the columns by name; a single value
    /// needs the column named <c>"Value"</c>. Interpolated values are sent as parameters.
    /// </summary>
    public async Task<List<T>> QueryAsync<T>(FormattableString sql)
    {
        await using var db = CreateDbContext();
        return await db.Database.SqlQuery<T>(sql).ToListAsync();
    }

    /// <summary>
    /// Runs <paramref name="sql"/>, for setting up a row the app can't write, such as clearing a
    /// seeded row's stamps. Interpolated values are sent as parameters.
    /// </summary>
    public async Task ExecuteSqlAsync(FormattableString sql)
    {
        await using var db = CreateDbContext();
        await db.Database.ExecuteSqlAsync(sql);
    }

    /// <summary>The index's <c>CREATE INDEX</c> statement, or null when there is no such index.</summary>
    public async Task<string?> IndexDefinitionAsync(string name)
    {
        await using var db = CreateDbContext();
        return await db.Database
            .SqlQuery<string>($"""SELECT indexdef AS "Value" FROM pg_indexes WHERE indexname = {name}""")
            .SingleOrDefaultAsync();
    }

    /// <summary>Every <c>app_logs</c> row as one string of all its columns, for searching for text anywhere in it.</summary>
    public async Task<List<string>> AppLogsAsTextAsync()
    {
        await using var db = CreateDbContext();
        return await db.Database
            .SqlQuery<string>($"""SELECT app_logs::text AS "Value" FROM app_logs""")
            .ToListAsync();
    }

    private const string RaiseTrigger = "aurum_test_raise";

    /// <summary>
    /// Makes every insert or update on <paramref name="table"/> fail when <paramref name="when"/>
    /// holds for the new row, e.g. <c>NEW."MoveId" IS NOT NULL</c>. A Postgres trigger, so it also
    /// catches writes EF's interceptors never see, such as <c>ExecuteUpdate</c>. It is global:
    /// call <see cref="DropTriggerAsync"/> in a <c>finally</c>.
    /// </summary>
    public async Task AddRaiseTriggerAsync(string table, string when)
    {
        var sql = $"""
            CREATE OR REPLACE FUNCTION {RaiseTrigger}() RETURNS trigger LANGUAGE plpgsql AS
                $$ BEGIN RAISE EXCEPTION '{RaiseTrigger} on %', TG_TABLE_NAME; END $$;
            CREATE TRIGGER {RaiseTrigger} BEFORE INSERT OR UPDATE ON "{table}"
                FOR EACH ROW WHEN ({when}) EXECUTE FUNCTION {RaiseTrigger}();
            """;

        await using var db = CreateDbContext();
        await db.Database.ExecuteSqlRawAsync(sql);
    }

    public async Task DropTriggerAsync(string table)
    {
        var sql = $"""DROP TRIGGER IF EXISTS {RaiseTrigger} ON "{table}" """;

        await using var db = CreateDbContext();
        await db.Database.ExecuteSqlRawAsync(sql);
    }

    private async Task ExecuteAsync(string sql)
    {
        var result = await _container.ExecScriptAsync(sql);
        if (result.ExitCode != 0)
        {
            throw new InvalidOperationException($"Fixture setup SQL failed: {result.Stderr}");
        }
    }

    public Task DisposeAsync() => _container.DisposeAsync().AsTask();
}

// Redis rides on this collection because AurumApiFactory needs both; a separate collection would
// start a second Postgres.
[CollectionDefinition(Name)]
public class PostgresCollection : ICollectionFixture<PostgresFixture>, ICollectionFixture<RedisFixture>
{
    public const string Name = "postgres";
}
