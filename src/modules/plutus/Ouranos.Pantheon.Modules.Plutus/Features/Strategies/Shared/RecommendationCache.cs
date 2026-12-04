using Ouranos.Pantheon.Modules.Plutus.Shared.Domain.Strategies;
using Ouranos.Pantheon.Modules.Shared.Contract.Domain;

namespace Ouranos.Pantheon.Modules.Plutus.Features.Strategies.Shared;

public static class RecommendationCache
{
    public static readonly TimeSpan Duration = TimeSpan.FromMinutes(5);

    /// <summary>
    ///     On every cached recommendation. A strategy's open positions decide what it recommends,
    ///     so a position write evicts by this tag.
    /// </summary>
    public const string AllTag = "plutus-recommendations";

    public static string TagFor(Id<Strategy> strategyId)
    {
        return $"plutus-recommendations:{strategyId.Value}";
    }
}
