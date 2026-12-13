using Aurum.App.Application.Explanations.Queries;
using Aurum.App.Application.Explanations.Validators;

namespace Aurum.Api.Tests.Validators;

public class GetExplanationQueryValidatorTests
{
    private readonly GetExplanationQueryValidator _validator = new();

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ValidateAsync_WithPositiveId_Passes(bool includeSources)
    {
        Assert.True((await _validator.ValidateAsync(new GetExplanationQuery(1, includeSources))).IsValid);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task ValidateAsync_WithIdBelowOne_Fails(long id)
    {
        var error = Assert.Single((await _validator.ValidateAsync(new GetExplanationQuery(id, true))).Errors);

        Assert.Equal(nameof(GetExplanationQuery.Id), error.PropertyName);
    }
}
