namespace Ouranos.Pantheon.Modules.Plutus.Shared.Domain.Strategies;

/// <param name="Recommendations">Orders the strategy would place now, best first.</param>
/// <param name="SymbolsConsidered">Symbols the strategy looked at.</param>
/// <param name="Rejections">
///     How many of those each gate removed. A symbol is counted once, at the first gate it fails,
///     so the counts and the recommendations add up to <paramref name="SymbolsConsidered" />.
/// </param>
public sealed record RecommendationSet(
    IReadOnlyList<StrategyRecommendation> Recommendations,
    int SymbolsConsidered,
    IReadOnlyList<RecommendationRejection> Rejections
);
