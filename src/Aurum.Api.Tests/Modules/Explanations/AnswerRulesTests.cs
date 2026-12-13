using Aurum.App.Application.Explanations;
using Aurum.App.Infrastructure.AI.Ollama.Answers;

namespace Aurum.Api.Tests.Modules.Explanations;

/// <summary>Pure: the five rules in plan decision 3, each broken on its own from an answer that fits.</summary>
public class AnswerRulesTests
{
    private const int Given = 6;

    private static readonly ExplanationAnswer Fits = new(
        "Gold rose 1.2% after U.S. CPI came in at 2.9%, below forecasts. Treasury yields and the dollar fell.",
        new CauseAnswer(Cause.InflationData, 90),
        [new CauseAnswer(Cause.TreasuryYields, 70), new CauseAnswer(Cause.DollarStrength, 60)],
        [1, 2, 3]);

    [Fact]
    public void Answer_that_fits_has_no_problem() =>
        Assert.Null(AnswerRules.Problem(Fits, Given));

    [Fact]
    public void Empty_article_list_fits() =>
        Assert.Null(AnswerRules.Problem(Fits with { ArticleNumbers = [] }, 0));

    [Theory]
    [InlineData(7)]
    [InlineData(0)]
    [InlineData(-1)]
    public void Unknown_article_number_fails(int number) =>
        Assert.Equal($"article number {number} was not given (1 to {Given})",
            AnswerRules.Problem(Fits with { ArticleNumbers = [1, number] }, Given));

    [Fact]
    public void Repeated_article_fails() =>
        Assert.Equal("article number 2 is used twice",
            AnswerRules.Problem(Fits with { ArticleNumbers = [2, 1, 2] }, Given));

    [Fact]
    public void More_than_five_articles_fails() =>
        Assert.Equal("6 article numbers, more than 5",
            AnswerRules.Problem(Fits with { ArticleNumbers = [1, 2, 3, 4, 5, 6] }, Given));

    [Theory]
    [InlineData(101)]
    [InlineData(-1)]
    public void Confidence_over_100_fails(int confidence) =>
        Assert.Equal($"confidence {confidence} for DollarStrength is outside 0 to 100",
            AnswerRules.Problem(Fits with
            {
                OtherCauses = [new CauseAnswer(Cause.DollarStrength, confidence)],
            }, Given));

    [Theory]
    [InlineData("Gold rose. Yields fell. The dollar fell. Stocks rose. Oil fell.", 5)]
    [InlineData("Gold rose 1.2% after U.S. CPI came in at 2.9%.", 1)]
    [InlineData("", 0)]
    public void Five_sentences_fails(string summary, int counted) =>
        Assert.Equal($"summary has {counted} sentences, not 2 to 4",
            AnswerRules.Problem(Fits with { Summary = summary }, Given));

    [Theory]
    [InlineData("Gold rose! Yields fell")]                       // no closing full stop
    [InlineData("Gold hit $3,450.50 at 13:15. The U.S. dollar fell 0.6%.")]
    public void Two_sentences_fit(string summary) =>
        Assert.Null(AnswerRules.Problem(Fits with { Summary = summary }, Given));

    [Fact]
    public void Main_cause_repeated_fails() =>
        Assert.Equal("cause InflationData is listed twice",
            AnswerRules.Problem(Fits with
            {
                OtherCauses = [new CauseAnswer(Cause.TreasuryYields, 70), new CauseAnswer(Cause.InflationData, 50)],
            }, Given));

    [Fact]
    public void Other_cause_listed_twice_fails() =>
        Assert.Equal("cause TreasuryYields is listed twice",
            AnswerRules.Problem(Fits with
            {
                OtherCauses = [new CauseAnswer(Cause.TreasuryYields, 70), new CauseAnswer(Cause.TreasuryYields, 50)],
            }, Given));
}
