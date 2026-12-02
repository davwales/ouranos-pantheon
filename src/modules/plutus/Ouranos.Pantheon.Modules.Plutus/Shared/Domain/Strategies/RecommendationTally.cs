namespace Ouranos.Pantheon.Modules.Plutus.Shared.Domain.Strategies;

/// <summary>
///     Counts the symbols each <see cref="RecommendationGate" /> removes while recommendations are
///     planned. Simulators run the same planning code without one.
/// </summary>
public sealed class RecommendationTally
{
    private readonly SortedDictionary<RecommendationGate, int> _counts = [];

    public IReadOnlyList<RecommendationRejection> Rejections =>
        [.. _counts.Select(c => new RecommendationRejection(c.Key, c.Value))];

    public void Reject(RecommendationGate gate, int count = 1)
    {
        if (count <= 0)
        {
            return;
        }

        _counts[gate] = _counts.GetValueOrDefault(gate) + count;
    }
}
