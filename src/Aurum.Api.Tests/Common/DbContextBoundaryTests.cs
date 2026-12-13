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
        "src/Aurum.Api.Tests/Modules/PastMoves/MoveEmbeddingRepositoryTests.cs",
        "src/Aurum.Api.Tests/Modules/Pricing/PriceEventRepositoryTests.cs",
        "src/Aurum.Api.Tests/Modules/Pricing/QuotaWindowRepositoryTests.cs",
        "src/Aurum.Api.Tests/Modules/Pricing/SchemaTests.cs",
        "src/Aurum.Api.Tests/Common/DbContextBoundaryTests.cs",   // this file: the pattern names the class
    ];

    // DataRegistration.cs may name the class on this one line, to register it (D-39).
    private const string Registration = "AddDbContext<AurumDbContext>";

    [Fact]
    public void Only_the_Data_project_uses_AurumDbContext()
    {
        var root = RepoRoot();
        var users = Directory.EnumerateFiles(Path.Combine(root, "src"), "*.cs", SearchOption.AllDirectories)
            .Select(f => Path.GetRelativePath(root, f).Replace('\\', '/'))
            .Where(f => !f.Contains("/obj/") && !f.Contains("/bin/"))
            .Where(f => !Allowed.Any(f.StartsWith))
            .Where(f => NamesContextInCode(Path.Combine(root, f), allowRegistration: f == "src/Aurum.App.ServiceRegistration/DataRegistration.cs"))
            .ToList();

        // These files reach the database context: use a repository or IUnitOfWork.
        Assert.Empty(users);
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
