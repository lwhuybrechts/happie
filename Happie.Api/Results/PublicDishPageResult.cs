using Happie.Api.Domain;

namespace Happie.Api.Results;

/// <summary>Result returned by the public dishes list operation.</summary>
public record PublicDishPageResult(
    IReadOnlyList<PublicDishFamily> Items,
    string? NextPageToken
);
