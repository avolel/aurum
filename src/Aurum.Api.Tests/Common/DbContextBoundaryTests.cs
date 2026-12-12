using System.Text.RegularExpressions;

namespace Aurum.Api.Tests.Common;

/// <summary>
/// Pins D-34: only Aurum.App.Infrastructure.Data uses AurumDbContext. Every other project goes
/// through repositories and IUnitOfWork. Reads the source files, so comments that name the class
/// don't count, but any line of code that names it, or calls CreateDbContext, does.
/// </summary>
public class DbContextBoundaryTests
{
    private static readonly Regex UsesContext = new(@"\bAurumDbContext\b|\bCreateDbContext\(");

    // Allowed for good (D-34). A path ending in "/" covers the whole folder.
    private static readonly string[] Allowed =
    [
        "src/Aurum.App.Infrastructure.Data/",
        "src/Aurum.Api.Tests/Infrastructure/PostgresFixture.cs",
        "src/Aurum.Api.Tests/Modules/Users/UserRepositoryTests.cs",
        "src/Aurum.Api.Tests/Modules/Pricing/SchemaTests.cs",
        "src/Aurum.Api.Tests/Common/DbContextBoundaryTests.cs",   // this file: the pattern names the class
    ];

    // Program.cs may name the class on this one line, to register it (D-5).
    private const string Registration = "AddDbContext<AurumDbContext>";

    // Broke the rule when D-34 was written. Remove a line when its file is fixed. Never add one.
    private static readonly HashSet<string> KnownViolations =
    [
        "src/Aurum.Api/Program.cs",
        "src/Aurum.Api.Tests/Handlers/GetCurrentUserQueryHandlerTests.cs",
        "src/Aurum.Api.Tests/Handlers/GetMacroSnapshotQueryHandlerTests.cs",
        "src/Aurum.Api.Tests/Handlers/GetPriceEventsQueryHandlerTests.cs",
        "src/Aurum.Api.Tests/Handlers/GetPriceHistoryQueryHandlerTests.cs",
        "src/Aurum.Api.Tests/Handlers/GetPriceSourcesQueryHandlerTests.cs",
        "src/Aurum.Api.Tests/Modules/AppLogs/AppLogDrainServiceTests.cs",
        "src/Aurum.Api.Tests/Modules/Auth/AuthEndpointsTests.cs",
        "src/Aurum.Api.Tests/Modules/Auth/TokenNeverLoggedTests.cs",
        "src/Aurum.Api.Tests/Modules/Macro/FredImporterTests.cs",
        "src/Aurum.Api.Tests/Modules/News/NewsImporterTests.cs",
        "src/Aurum.Api.Tests/Modules/PastMoves/MoveEmbeddingSqlTests.cs",
        "src/Aurum.Api.Tests/Modules/PastMoves/PastMoveSeederTests.cs",
        "src/Aurum.Api.Tests/Modules/Pricing/DeltaEngineWarmupTests.cs",
        "src/Aurum.Api.Tests/Modules/Pricing/LatestQuoteCacheWarmupTests.cs",
        "src/Aurum.Api.Tests/Modules/Pricing/PriceEventSqlTests.cs",
        "src/Aurum.Api.Tests/Modules/Pricing/PriceMoveGroupingDatabaseTests.cs",
        "src/Aurum.Api.Tests/Modules/Pricing/PricePollingServiceTests.cs",
        "src/Aurum.Api.Tests/Modules/Pricing/QuotaGovernorTests.cs",
        "src/Aurum.Api.Tests/Modules/Pricing/QuotaHandlerTests.cs",
        "src/Aurum.Api.Tests/Modules/Pricing/ResilienceWiringTests.cs",
        "src/Aurum.App.Application/Macro/Handlers/Queries/GetMacroSnapshotQueryHandler.cs",
        "src/Aurum.App.Application/PastMoves/MoveEmbeddingSql.cs",
        "src/Aurum.App.Application/PastMoves/PastMoveSeeder.cs",
        "src/Aurum.App.Application/Prices/Handlers/Queries/GetPriceEventsQueryHandler.cs",
        "src/Aurum.App.Application/Prices/Handlers/Queries/GetPriceHistoryQueryHandler.cs",
        "src/Aurum.App.Application/Prices/Handlers/Queries/GetPriceSourcesQueryHandler.cs",
        "src/Aurum.App.Application/Users/Handlers/Queries/GetCurrentUserQueryHandler.cs",
        "src/Aurum.App.Infrastructure.Pricing/Cache/LatestQuoteCache.cs",
        "src/Aurum.App.Infrastructure.Pricing/Deltas/DeltaEngine.cs",
        "src/Aurum.App.Infrastructure.Pricing/Deltas/PriceEventSql.cs",
        "src/Aurum.App.Infrastructure.Pricing/Deltas/PriceMoveGrouping.cs",
        "src/Aurum.App.Infrastructure.Pricing/Jobs/MacroPollingService.cs",
        "src/Aurum.App.Infrastructure.Pricing/Jobs/PricePollingService.cs",
        "src/Aurum.App.Infrastructure.Pricing/Macro/FredImporter.cs",
        "src/Aurum.App.Infrastructure.Pricing/News/NewsImporter.cs",
        "src/Aurum.App.Infrastructure.Pricing/Quota/PostgresQuotaGovernor.cs",
        "src/Aurum.App.Logging/AppLogDrainService.cs",
    ];

    [Fact]
    public void Only_the_Data_project_uses_AurumDbContext()
    {
        var root = RepoRoot();
        var users = Directory.EnumerateFiles(Path.Combine(root, "src"), "*.cs", SearchOption.AllDirectories)
            .Select(f => Path.GetRelativePath(root, f).Replace('\\', '/'))
            .Where(f => !f.Contains("/obj/") && !f.Contains("/bin/"))
            .Where(f => !Allowed.Any(f.StartsWith))
            .Where(f => NamesContextInCode(Path.Combine(root, f), allowRegistration: f == "src/Aurum.Api/Program.cs"))
            .ToHashSet();

        // A file not on the list reached the database context: use a repository or IUnitOfWork.
        Assert.Empty(users.Except(KnownViolations));
        // A file on the list no longer uses it: remove its line above.
        Assert.Empty(KnownViolations.Except(users));
    }

    private static bool NamesContextInCode(string path, bool allowRegistration) =>
        File.ReadLines(path)
            .Where(line => !line.TrimStart().StartsWith("//"))   // also skips /// doc comments
            .Where(line => !(allowRegistration && line.Contains(Registration)))
            .Any(UsesContext.IsMatch);

    internal static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Aurum.slnx")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new InvalidOperationException("Aurum.slnx not found above the test folder.");
    }
}
