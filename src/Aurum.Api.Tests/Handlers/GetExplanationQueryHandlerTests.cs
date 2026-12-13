using Aurum.Api.Tests.Infrastructure;
using Aurum.App.Application.Explanations.Handlers.Queries;
using Aurum.App.Application.Explanations.Queries;
using Aurum.App.DTOs.Explanations;
using Aurum.App.Infrastructure.Data.Repositories.Explanations;
using Aurum.App.SharedKernel.Constants;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

namespace Aurum.Api.Tests.Handlers;

[Collection(PostgresCollection.Name)]
public class GetExplanationQueryHandlerTests(PostgresFixture fixture) : IAsyncLifetime
{
    private static readonly DateTimeOffset T0 = new(2026, 11, 3, 9, 0, 0, TimeSpan.Zero);

    private readonly FakeTimeProvider _clock = new(T0);

    private ExplanationSeeder? _seeder;

    private ExplanationSeeder Seed => _seeder ??= new(fixture, _clock);

    public Task InitializeAsync() => fixture.ClearAsync(
        "explanation_sources", "explanation_factors", "explanations", "price_events", "price_moves", "news_articles");

    public Task DisposeAsync() => Task.CompletedTask;

    private async Task<ExplanationDto?> HandleAsync(long id, bool includeSources)
    {
        await using var scope = fixture.CreateScope();

        return await new GetExplanationQueryHandler(scope.ServiceProvider.GetRequiredService<IExplanationRepository>())
            .Handle(new GetExplanationQuery(id, includeSources), CancellationToken.None);
    }

    // Three articles, cited out of Id order, so "in cited order" is not "in Id order" by luck.
    private async Task<(long Id, List<long> Articles)> PublishedAsync()
    {
        var (id, moveId) = (await Seed.QueueAsync()).Single();
        await Seed.AddEventAsync(moveId, 0.31m);
        var articles = await Seed.AddArticlesAsync(3);
        _clock.Advance(TimeSpan.FromMinutes(7));

        // The main cause comes last and has the lower confidence: it must still come first.
        await Seed.PublishAsync(id,
            [new("GeopoliticalRisk", 80, IsMain: false), new("FedAndRates", 20, IsMain: false), new("DollarStrength", 60, IsMain: true)],
            [articles[2], articles[0], articles[1]]);

        return (id, articles);
    }

    [Fact]
    public async Task Handle_WithSources_ReturnsTheFullExplanation()
    {
        var (id, _) = await PublishedAsync();

        var dto = await HandleAsync(id, includeSources: true);

        Assert.NotNull(dto);
        Assert.Equal(
            (id, SupportedSymbol.Gold, PriceEventDirection.Up, (decimal?)0.31m, ExplanationStatus.Published, "DollarStrength", (int?)60),
            (dto.Id, dto.Symbol, dto.Direction, dto.LargestDeltaPercent, dto.Status, dto.MainCause, dto.Confidence));
        Assert.Equal((T0, (DateTimeOffset?)T0.AddMinutes(7), 0), (dto.QueuedAt, dto.FinishedAt, dto.Attempts));
        Assert.Equal(
            ("gemma3:12b", "sha256:abc", "0.12.0", "v1", "v2", (double?)0.2, (int?)42, (int?)8192),
            (dto.Model, dto.ModelDigest, dto.OllamaVersion, dto.ExplainPromptVersion, dto.CheckPromptVersion,
                dto.Temperature, dto.Seed, dto.ContextWindow));

        Assert.Equal(
            [new("DollarStrength", 60, true), new("GeopoliticalRisk", 80, false), new ExplanationFactorDto("FedAndRates", 20, false)],
            dto.Factors);

        Assert.Equal(3, dto.SourceCount);
        Assert.Equal([(1, "Gold story 3"), (2, "Gold story 1"), (3, "Gold story 2")],
            dto.Sources.Select(s => (s.Position, s.Title)));
        Assert.All(dto.Sources, s => Assert.Equal(("fxstreet", T0), (s.Source, s.PublishedAt)));
        Assert.StartsWith("https://example.test/", dto.Sources[0].Url);
    }

    [Fact]
    public async Task Handle_WithoutSources_LeavesThemEmptyButCountsThem()
    {
        var (id, _) = await PublishedAsync();

        var dto = await HandleAsync(id, includeSources: false);

        Assert.NotNull(dto);
        Assert.Empty(dto.Sources);
        Assert.Equal(3, dto.SourceCount);
        Assert.Equal(3, dto.Factors.Count);
    }

    [Fact]
    public async Task Handle_WaitingRow_HasNoFactorsOrSources()
    {
        var (id, _) = (await Seed.QueueAsync()).Single();

        var dto = await HandleAsync(id, includeSources: true);

        Assert.NotNull(dto);
        Assert.Equal((ExplanationStatus.Waiting, (string?)null, (string?)null, 0), (dto.Status, dto.MainCause, dto.Model, dto.SourceCount));
        Assert.Empty(dto.Factors);
        Assert.Empty(dto.Sources);
    }

    [Fact]
    public async Task Handle_WithMissingId_ReturnsNull()
    {
        var (id, _) = (await Seed.QueueAsync()).Single();

        Assert.Null(await HandleAsync(id + 1000, includeSources: true));
    }
}
