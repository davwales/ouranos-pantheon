using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Ardalis.GuardClauses;
using Microsoft.Extensions.Logging;
using Ouranos.Pantheon.Modules.Plutus.Features.DataLoaders.Ffxiv.Messages;
using Ouranos.Pantheon.Modules.Plutus.Features.DataLoaders.Ffxiv.XivApi;
using Ouranos.Pantheon.Modules.Plutus.Features.DataLoaders.Shared;
using Ouranos.Pantheon.Modules.Plutus.Shared.Domain.Trades;
using Ouranos.Pantheon.Modules.Shared.Contract.Domain;
using Ouranos.Pantheon.Modules.Shared.Contract.WebSockets.Listeners;
using Ouranos.Pantheon.Modules.Shared.Contract.WebSockets.WebSocketClients;

namespace Ouranos.Pantheon.Modules.Plutus.Features.DataLoaders.Ffxiv;

public sealed class FfxivListener : IListener<SaleMessage>
{
    private readonly ILogger<FfxivListener> _logger;
    private readonly IGetItems _getItems;
    private readonly IQueueTradeMessages _queueTradeMessages;

    public FfxivListener(
        ILogger<FfxivListener> logger,
        IGetItems getItems,
        IQueueTradeMessages queueTradeMessages
    )
    {
        Guard.Against.Null(logger);
        Guard.Against.Null(getItems);
        Guard.Against.Null(queueTradeMessages);

        _logger = logger;
        _getItems = getItems;
        _queueTradeMessages = queueTradeMessages;
    }

    public async Task HandleMessageAsync(
        SaleMessage message,
        IWebSocketClient _,
        CancellationToken cancellationToken = default
    )
    {
        _logger.LogTrace("Handling message '{message}'.", message);
        cancellationToken.ThrowIfCancellationRequested();

        var sales = message
            .Sales.Select(s => new ProcessTradeSaleInput(
                s.Hq,
                s.PricePerUnit,
                s.Quantity,
                DateTimeOffset.FromUnixTimeSeconds(s.Timestamp)
            ))
            .ToList();

        if (sales.Count == 0)
        {
            _logger.LogDebug("There are no sales to process.");
            return;
        }

        var itemCode = message.Item.ToString();

        const string hqCode = "hq";
        var hqItem = await _getItems.GetItemAsync(itemCode, true, cancellationToken);

        const string nqCode = "nq";
        var nqItem = await _getItems.GetItemAsync(itemCode, false, cancellationToken);

        var occurrences = new Dictionary<ProcessTradeSaleInput, int>();

        var messages = sales
            .Select(sale =>
            {
                var occurrence = occurrences.GetValueOrDefault(sale);
                occurrences[sale] = occurrence + 1;

                var item = sale.IsHighQuality ? hqItem : nqItem;
                if (item is not null)
                {
                    return new TradeMessage(
                        CreateTradeId(message, sale, occurrence),
                        Producer.Ffxiv,
                        itemCode,
                        sale.IsHighQuality ? hqCode : nqCode,
                        item.SymbolName,
                        sale.Price,
                        sale.Volume,
                        sale.Timestamp,
                        item.AdditionalFields
                    );
                }

                _logger.LogWarning(
                    "Trade item '{itemCode}' '{isHighQuality}' is missing.",
                    itemCode,
                    sale.IsHighQuality
                );
                return null;
            })
            .Where(x => x is not null)
            .OfType<TradeMessage>()
            .ToList();

        await _queueTradeMessages.QueueMessages(messages, cancellationToken);
        _logger.LogDebug("Successfully handled message.");
    }

    /// <summary>
    ///     The feed repeats sales it already sent, so the id comes from the sale itself and the
    ///     consumer drops the repeats. <paramref name="occurrence" /> keeps identical sales within
    ///     one message apart.
    /// </summary>
    private static Id<Trade> CreateTradeId(
        SaleMessage message,
        ProcessTradeSaleInput sale,
        int occurrence
    )
    {
        var key = string.Create(
            CultureInfo.InvariantCulture,
            $"{message.World}|{message.Item}|{sale.IsHighQuality}|{sale.Price}|{sale.Volume}|{sale.Timestamp.ToUnixTimeSeconds()}|{occurrence}"
        );
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(key));

        return new Id<Trade>(new Guid(hash.AsSpan(0, 16)).ToString());
    }
}
