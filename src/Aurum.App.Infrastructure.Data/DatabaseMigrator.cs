using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Aurum.App.Infrastructure.Data;

/// <summary>Applies the migrations at startup, so <c>Program.cs</c> never touches the context (D-34).</summary>
public static class DatabaseMigrator
{
    /// <remarks>
    /// Single-instance only: concurrent migrations race. Becomes a separate step with Phase 5's replicas.
    /// </remarks>
    public static async Task MigrateAsync(IServiceProvider services)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AurumDbContext>();
        await db.Database.MigrateAsync();
    }
}
