namespace Aurum.App.DTOs.Explanations;

/// <summary>A finished explanation, to save over its waiting row.</summary>
/// <param name="Status"><c>Published</c> or <c>AwaitingConfirmation</c>.</param>
/// <param name="Reason">Why it is AwaitingConfirmation; null when Published.</param>
/// <param name="Confidence">The main cause's confidence.</param>
/// <param name="SourceArticleIds"><c>news_articles</c> Ids, in the order the model cited them.</param>
public sealed record NewExplanationResult(
    string Status,
    string? Reason,
    string Summary,
    int Confidence,
    int CheckScore,
    string Model,
    string ModelDigest,
    string OllamaVersion,
    string ExplainPromptVersion,
    string CheckPromptVersion,
    double Temperature,
    int Seed,
    int ContextWindow,
    string WritePrompt,
    string CheckPrompt,
    string WriteAnswerJson,
    string CheckAnswerJson,
    IReadOnlyList<NewExplanationFactor> Factors,
    IReadOnlyList<long> SourceArticleIds);

/// <param name="Cause">The name of a <c>Cause</c> enum value.</param>
public sealed record NewExplanationFactor(string Cause, int Confidence, bool IsMain);
