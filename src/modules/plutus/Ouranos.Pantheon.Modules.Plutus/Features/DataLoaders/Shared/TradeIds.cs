using System.Security.Cryptography;
using System.Text;
using Ouranos.Pantheon.Modules.Plutus.Shared.Domain.Trades;
using Ouranos.Pantheon.Modules.Shared.Contract.Domain;

namespace Ouranos.Pantheon.Modules.Plutus.Features.DataLoaders.Shared;

internal static class TradeIds
{
    /// <summary>
    /// Derives the id from what identifies the trade at its source, so that the consumer drops a
    /// trade that is published twice.
    /// </summary>
    public static Id<Trade> FromKey(string key)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(key));

        return new Id<Trade>(new Guid(hash.AsSpan(0, 16)).ToString());
    }
}
