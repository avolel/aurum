using System.Text.RegularExpressions;

namespace Aurum.Api.Tests.Common;

/// <summary>
/// Pins D-35: no entity leaves Aurum.App.Infrastructure.Data. Repositories return DTOs from
/// Aurum.App.DTOs and take input records. Reads the source files the way DbContextBoundaryTests
/// does: a line of code that names the entities' namespace counts, a comment does not.
/// </summary>
public class EntityBoundaryTests
{
    private static readonly Regex NamesEntities = new(@"\bInfrastructure\.Data\.Entities\b");

    // Allowed for good (D-35). A path ending in "/" covers the whole folder.
    private static readonly string[] Allowed =
    [
        "src/Aurum.App.Infrastructure.Data/",
        "src/Aurum.Api.Tests/Infrastructure/PostgresFixture.cs",
        "src/Aurum.Api.Tests/Infrastructure/FailingExplanationSaveInterceptor.cs",
        "src/Aurum.Api.Tests/Infrastructure/FailingTickSaveInterceptor.cs",
        "src/Aurum.Api.Tests/Modules/Users/UserRepositoryTests.cs",
        "src/Aurum.Api.Tests/Modules/PastMoves/MoveEmbeddingRepositoryTests.cs",
        "src/Aurum.Api.Tests/Modules/Pricing/SchemaTests.cs",
        "src/Aurum.Api.Tests/Common/EntityBoundaryTests.cs",   // this file: the pattern names the namespace
    ];

    // Broke the rule when D-35 was written. Remove a line when its file is fixed. Never add one.
    private static readonly HashSet<string> KnownViolations =
    [
        "src/Aurum.Api.Tests/Handlers/ChangeOwnPasswordCommandHandlerTests.cs",
        "src/Aurum.Api.Tests/Handlers/GetCurrentUserQueryHandlerTests.cs",
        "src/Aurum.Api.Tests/Handlers/GetMacroSnapshotQueryHandlerTests.cs",
        "src/Aurum.Api.Tests/Handlers/GetPriceEventsQueryHandlerTests.cs",
        "src/Aurum.Api.Tests/Handlers/RegisterCommandHandlerTests.cs",
        "src/Aurum.Api.Tests/Handlers/SetUserPasswordCommandHandlerTests.cs",
        "src/Aurum.Api.Tests/Handlers/SetUserStatusCommandHandlerTests.cs",
        "src/Aurum.Api.Tests/Handlers/SignInCommandHandlerTests.cs",
        "src/Aurum.Api.Tests/Infrastructure/TickReplay.cs",
        "src/Aurum.Api.Tests/Modules/AppLogs/AppLogDrainServiceTests.cs",
        "src/Aurum.Api.Tests/Modules/AppLogs/AppLogServiceTests.cs",
        "src/Aurum.Api.Tests/Modules/Macro/FredImporterTests.cs",
        "src/Aurum.Api.Tests/Modules/Macro/MacroPollingServiceTests.cs",
        "src/Aurum.Api.Tests/Modules/News/NewsImporterTests.cs",
        "src/Aurum.Api.Tests/Modules/PastMoves/MoveTextTests.cs",
        "src/Aurum.Api.Tests/Modules/PastMoves/PastMoveSeederTests.cs",
        "src/Aurum.Api.Tests/Modules/Pricing/PriceEventSqlTests.cs",
        "src/Aurum.Api.Tests/Modules/Pricing/PriceMoveGroupingDatabaseTests.cs",
        "src/Aurum.Api.Tests/Modules/Pricing/PriceMoveGroupingTests.cs",
        "src/Aurum.Api.Tests/Modules/Pricing/PricePollingServiceTests.cs",
        "src/Aurum.Api.Tests/Modules/Pricing/QuotaGovernorTests.cs",
        "src/Aurum.App.Application/PastMoves/MoveFacts.cs",
        "src/Aurum.App.Application/Prices/Validators/GetPriceHistoryQueryValidator.cs",
        "src/Aurum.App.Application/Sessions/Handlers/Commands/SignInCommandHandler.cs",
        "src/Aurum.App.Application/Users/Handlers/Commands/RegisterCommandHandler.cs",
        "src/Aurum.App.Infrastructure.Auth/Passwords/PasswordService.cs",
        "src/Aurum.App.Infrastructure.Pricing/Deltas/PriceEventSql.cs",
        "src/Aurum.App.Infrastructure.Pricing/Deltas/PriceMoveGrouping.cs",
        "src/Aurum.App.Infrastructure.Pricing/Deltas/SignificanceClassifier.cs",
        "src/Aurum.App.Infrastructure.Pricing/Jobs/MacroPollingService.cs",
        "src/Aurum.App.Infrastructure.Pricing/Jobs/PricePollingService.cs",
        "src/Aurum.App.Infrastructure.Pricing/Macro/FredImporter.cs",
        "src/Aurum.App.Infrastructure.Pricing/News/NewsImporter.cs",
        "src/Aurum.App.Infrastructure.Pricing/Quota/PostgresQuotaGovernor.cs",
        "src/Aurum.App.Infrastructure.Pricing/Sources/PriceQuote.cs",
        "src/Aurum.App.Logging/AppLogDrainService.cs",
        "src/Aurum.App.Logging/AppLogService.cs",
        "src/Aurum.App.Logging/IAppLogQueue.cs",
    ];

    [Fact]
    public void No_entity_is_named_outside_the_Data_project()
    {
        var root = DbContextBoundaryTests.RepoRoot();
        var users = Directory.EnumerateFiles(Path.Combine(root, "src"), "*.cs", SearchOption.AllDirectories)
            .Select(f => Path.GetRelativePath(root, f).Replace('\\', '/'))
            .Where(f => !f.Contains("/obj/") && !f.Contains("/bin/"))
            .Where(f => !Allowed.Any(f.StartsWith))
            .Where(f => File.ReadLines(Path.Combine(root, f))
                .Where(line => !line.TrimStart().StartsWith("//"))   // also skips /// doc comments
                .Any(NamesEntities.IsMatch))
            .ToHashSet();

        // A file not on the list named an entity: take a DTO or input record from Aurum.App.DTOs.
        Assert.Empty(users.Except(KnownViolations));
        // A file on the list no longer names one: remove its line above.
        Assert.Empty(KnownViolations.Except(users));
    }
}
