using System.ComponentModel.DataAnnotations;

namespace Aurum.App.Application.PastMoves;

public sealed class PastMovesOptions
{
    public const string SectionName = "PastMoves";

    /// <summary>Stooq's daily XAUUSD file, downloaded by hand (D-33). Missing is allowed: the seed is skipped.</summary>
    [Required(AllowEmptyStrings = false)] public string SeedFile { get; set; } = "";
}
