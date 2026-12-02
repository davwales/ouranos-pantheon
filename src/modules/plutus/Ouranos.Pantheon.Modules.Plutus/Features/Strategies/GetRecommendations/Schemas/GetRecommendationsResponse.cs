using Ouranos.Pantheon.Modules.Plutus.Shared.Domain.Strategies;

namespace Ouranos.Pantheon.Modules.Plutus.Features.Strategies.GetRecommendations.Schemas;

/// <param name="Recommendations">Orders the strategy would place now.</param>
/// <param name="VolumeParticipationRate">The participation rate the orders were sized with.</param>
/// <param name="SymbolsConsidered">Symbols the strategy looked at.</param>
/// <param name="Rejections">
///     How many of those each gate removed; with the recommendations they add up to
///     <paramref name="SymbolsConsidered" />.
/// </param>
public sealed record GetRecommendationsResponse(
    IReadOnlyList<StrategyRecommendation> Recommendations,
    decimal VolumeParticipationRate,
    int SymbolsConsidered,
    IReadOnlyList<RecommendationRejection> Rejections
);
