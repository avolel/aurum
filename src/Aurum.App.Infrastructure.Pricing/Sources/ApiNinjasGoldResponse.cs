using System.Text.Json.Serialization;

namespace Aurum.App.Infrastructure.Pricing.Sources;

public sealed record ApiNinjasGoldResponse
{
    [JsonPropertyName("price")]
    public decimal? Price { get; init; }

    [JsonPropertyName("updated")]
    public long? Updated { get; init; }
}
