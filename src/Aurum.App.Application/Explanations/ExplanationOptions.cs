using System.ComponentModel.DataAnnotations;

namespace Aurum.App.Application.Explanations;

public sealed class ExplanationOptions
{
    public const string SectionName = "Explanations";

    /// <summary>The wait after each pass over the queue. Also the gap between a failing row's attempts.</summary>
    public TimeSpan PollInterval { get; set; }

    /// <summary>Attempts before a row is marked Failed. Ollama down counts as one (plan, the fork).</summary>
    [Range(1, 10)] public int MaxAttempts { get; set; }

    /// <summary>A check score below this publishes as AwaitingConfirmation (decision 2).</summary>
    [Range(0, 100)] public int CheckPassScore { get; set; }

    /// <summary>The background's size in characters, about 4 per word-piece (decision 5).</summary>
    [Range(1000, 200_000)] public int BackgroundCharBudget { get; set; }

    /// <summary>How many similar past moves the background lists.</summary>
    [Range(1, 20)] public int SimilarMoves { get; set; }
}
