using Aurum.App.Application.Explanations.Queries;
using Aurum.App.Application.Explanations.Validators;
using Aurum.App.SharedKernel.Common;
using Aurum.App.SharedKernel.Constants;

namespace Aurum.Api.Tests.Validators;

public class GetExplanationsQueryValidatorTests
{
    private readonly GetExplanationsQueryValidator _validator = new();

    private static GetExplanationsQuery Query(
        string symbol = SupportedSymbol.Gold, string? status = null, string? cursor = null) =>
        new(symbol, status, Limit: null, cursor);

    [Fact]
    public async Task ValidateAsync_WithNoFilters_Passes()
    {
        Assert.True((await _validator.ValidateAsync(Query())).IsValid);
    }

    [Theory]
    [InlineData(ExplanationStatus.Waiting)]
    [InlineData(ExplanationStatus.Published)]
    [InlineData(ExplanationStatus.AwaitingConfirmation)]
    [InlineData(ExplanationStatus.Failed)]
    public async Task ValidateAsync_WithEveryStatus_Passes(string status)
    {
        Assert.True((await _validator.ValidateAsync(Query(status: status))).IsValid);
    }

    [Theory]
    [InlineData("")]
    [InlineData("published")]
    [InlineData("Done")]
    public async Task ValidateAsync_WithUnknownOrWrongCaseStatus_FailsListingTheStatuses(string status)
    {
        var error = Assert.Single((await _validator.ValidateAsync(Query(status: status))).Errors);

        Assert.Equal(nameof(GetExplanationsQuery.Status), error.PropertyName);
        Assert.Contains(ExplanationStatus.AwaitingConfirmation, error.ErrorMessage);
    }

    [Fact]
    public async Task ValidateAsync_WithUnsupportedSymbol_Fails()
    {
        var error = Assert.Single((await _validator.ValidateAsync(Query(symbol: "XPTUSD"))).Errors);

        Assert.Equal(nameof(GetExplanationsQuery.Symbol), error.PropertyName);
    }

    [Fact]
    public async Task ValidateAsync_WithIssuedCursor_Passes()
    {
        var cursor = new Cursor(new DateTimeOffset(2026, 11, 3, 9, 0, 0, TimeSpan.Zero), 12).Encode();

        Assert.True((await _validator.ValidateAsync(Query(cursor: cursor))).IsValid);
    }

    [Fact]
    public async Task ValidateAsync_WithMalformedCursor_Fails()
    {
        var error = Assert.Single((await _validator.ValidateAsync(Query(cursor: "page-2"))).Errors);

        Assert.Equal(nameof(GetExplanationsQuery.Cursor), error.PropertyName);
    }
}
