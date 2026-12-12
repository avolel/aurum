using Aurum.App.Infrastructure.Pricing.Sources;
using Aurum.App.SharedKernel.Constants;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Aurum.Api.Tests.Infrastructure;

/// <summary>
/// The fixture helpers no other test uses yet. The rest are covered by the tests that call them.
/// </summary>
[Collection(PostgresCollection.Name)]
public class PostgresFixtureTests(PostgresFixture fixture) : IAsyncLifetime
{
    private const decimal Blocked = 13.13m;

    private static readonly DateTimeOffset Now = PostgresFixture.RecentMinute;

    public Task InitializeAsync() => fixture.ClearAsync("price_ticks");

    public Task DisposeAsync() => fixture.ClearAsync("price_ticks");

    private Task SeedAsync(decimal mid) =>
        fixture.SeedTicksAsync((SupportedSymbol.Gold, Now, mid, GoldApiIoSource.SourceCode));

    [Fact]
    public async Task Raise_trigger_fails_matching_writes_only_until_dropped()
    {
        await fixture.AddRaiseTriggerAsync("price_ticks", $"""NEW."Mid" = {Blocked}""");
        try
        {
            var error = await Assert.ThrowsAsync<DbUpdateException>(() => SeedAsync(Blocked));
            Assert.Equal(PostgresErrorCodes.RaiseException, Assert.IsType<PostgresException>(error.InnerException).SqlState);

            await SeedAsync(Blocked + 1);   // the condition decides, not the table
        }
        finally
        {
            await fixture.DropTriggerAsync("price_ticks");
        }

        await SeedAsync(Blocked);
    }
}
