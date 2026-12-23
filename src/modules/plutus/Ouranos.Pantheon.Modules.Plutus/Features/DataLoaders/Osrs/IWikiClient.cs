using Ouranos.Pantheon.Modules.Plutus.Features.DataLoaders.Osrs.Models;

namespace Ouranos.Pantheon.Modules.Plutus.Features.DataLoaders.Osrs;

public interface IWikiClient
{
    Task<List<Mapping>> GetMappings(CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets the five-minute interval that starts at <paramref name="timestamp"/>, or the latest one.
    /// </summary>
    Task<PriceResponse> GetPrices(
        DateTimeOffset? timestamp = null,
        CancellationToken cancellationToken = default
    );
}
