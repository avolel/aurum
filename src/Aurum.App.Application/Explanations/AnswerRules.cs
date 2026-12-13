using System.Text.RegularExpressions;
using Aurum.App.Infrastructure.AI.Ollama.Answers;

namespace Aurum.App.Application.Explanations;

/// <summary>
/// The checks the JSON schema can't make (plan decision 3, left to item 6 by D-30). A broken rule is a
/// shape failure: the pipeline treats it like bad JSON and the attempt is used up.
/// </summary>
public static partial class AnswerRules
{
    public const int MaxArticles = 5;
    public const int MinSentences = 2;
    public const int MaxSentences = 4;

    /// <summary>Returns the first broken rule, or null when the answer fits.</summary>
    /// <param name="articleCount">How many numbered articles the background gave the model.</param>
    public static string? Problem(ExplanationAnswer answer, int articleCount)
    {
        CauseAnswer[] causes = [answer.MainCause, .. answer.OtherCauses];

        if (causes.FirstOrDefault(c => c.Confidence is < 0 or > 100) is { } badConfidence)
            return $"confidence {badConfidence.Confidence} for {badConfidence.Cause} is outside 0 to 100";

        // One check covers the main cause repeated in the others and an other cause listed twice. Both
        // would also break the unique (ExplanationId, Cause) index when the result is saved.
        if (causes.GroupBy(c => c.Cause).FirstOrDefault(g => g.Count() > 1) is { } repeatedCause)
            return $"cause {repeatedCause.Key} is listed twice";

        if (answer.ArticleNumbers.Count > MaxArticles)
            return $"{answer.ArticleNumbers.Count} article numbers, more than {MaxArticles}";

        if (answer.ArticleNumbers.Where(n => n < 1 || n > articleCount).Select(n => (int?)n).FirstOrDefault()
            is { } unknown)
            return $"article number {unknown} was not given (1 to {articleCount})";

        if (answer.ArticleNumbers.GroupBy(n => n).FirstOrDefault(g => g.Count() > 1) is { } repeatedArticle)
            return $"article number {repeatedArticle.Key} is used twice";

        var sentences = CountSentences(answer.Summary);
        if (sentences is < MinSentences or > MaxSentences)
            return $"summary has {sentences} sentences, not {MinSentences} to {MaxSentences}";

        return null;
    }

    /// <summary>
    /// Rough by design. Text ending without a full stop still counts as a sentence. A decimal ("2.9%")
    /// doesn't end one, and neither does a single capital before the dot ("U.S."). "Mr. Powell" would
    /// count as two; the prompt asks for plain English, so that is accepted.
    /// </summary>
    private static int CountSentences(string summary) =>
        SentenceEnd().Split(summary).Count(s => !string.IsNullOrWhiteSpace(s));

    [GeneratedRegex(@"(?<!\b[A-Z])[.!?]+(?=\s|$)", RegexOptions.CultureInvariant)]
    private static partial Regex SentenceEnd();
}
