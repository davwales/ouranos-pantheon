namespace Ouranos.Pantheon.Modules.Plutus.Shared.Domain.Strategies;

/// <param name="Gate">The check that failed.</param>
/// <param name="Count">Symbols it removed.</param>
public sealed record RecommendationRejection(RecommendationGate Gate, int Count);
