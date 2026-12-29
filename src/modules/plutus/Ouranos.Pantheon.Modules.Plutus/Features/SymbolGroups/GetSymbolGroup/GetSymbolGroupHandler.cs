using Ardalis.GuardClauses;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Ouranos.Pantheon.Modules.Plutus.Features.SymbolGroups.GetSymbolGroup.Schemas;
using Ouranos.Pantheon.Modules.Plutus.Shared.Database;
using Ouranos.Pantheon.Modules.Plutus.Shared.Domain.Symbols;
using Ouranos.Pantheon.Modules.Plutus.Shared.Domain.Trades;
using Ouranos.Pantheon.Modules.Shared.Contract.Application;
using Ouranos.Pantheon.Modules.Shared.Contract.Domain;

namespace Ouranos.Pantheon.Modules.Plutus.Features.SymbolGroups.GetSymbolGroup;

public sealed class GetSymbolGroupHandler
    : IPantheonHandler<GetSymbolGroupInput, GetSymbolGroupResponse>
{
    private readonly PlutusDbContext _dbContext;
    private readonly ILogger<GetSymbolGroupHandler> _logger;

    public GetSymbolGroupHandler(ILogger<GetSymbolGroupHandler> logger, PlutusDbContext dbContext)
    {
        Guard.Against.Null(logger);
        Guard.Against.Null(dbContext);

        _logger = logger;
        _dbContext = dbContext;
    }

    public async Task<GetSymbolGroupResponse> Handle(
        GetSymbolGroupInput query,
        CancellationToken cancellationToken = default
    )
    {
        _logger.LogTrace("Attempting to handle get symbol group query '{@query}'.", query);
        cancellationToken.ThrowIfCancellationRequested();

        var group = await _dbContext
            .SymbolGroups.AsNoTracking()
            .Include(sg => sg.Members)
                .ThenInclude(m => m.Symbol)
            .FirstOrDefaultAsync(sg => sg.Id == query.SymbolGroupId, cancellationToken);

        Guard.Against.NotFound(query.SymbolGroupId, group);

        var memberIds = group.Members.Select(m => m.SymbolId).ToList();
        var (snapshotLookup, signalLookup) = await LoadLookupsAsync(
            memberIds,
            query,
            cancellationToken
        );

        var symbols = group
            .Members.Select(m =>
            {
                var snapshot = snapshotLookup.GetValueOrDefault(m.SymbolId);
                var foundSignalScore = signalLookup.TryGetValue(m.SymbolId, out var signalScore);

                return new SymbolGroupSymbolResponse(
                    m.SymbolId,
                    m.Symbol.Code,
                    m.Symbol.Subcode,
                    m.Symbol.Name,
                    m.AddedAt,
                    Volume: snapshot?.TotalVolume,
                    Gain: snapshot?.TotalGain,
                    Roi: snapshot?.Roi,
                    SignalScore: foundSignalScore ? signalScore : null
                );
            })
            .ToList();

        _logger.LogDebug("Successfully handled get symbol group request.");
        return new GetSymbolGroupResponse(
            group.Id,
            group.MarketId,
            group.Name,
            group.Description,
            symbols
        );
    }

    private async Task<(
        Dictionary<Id<Symbol>, MarketTradeSnapshot>,
        Dictionary<Id<Symbol>, decimal>
    )> LoadLookupsAsync(
        List<Id<Symbol>> memberIds,
        GetSymbolGroupInput query,
        CancellationToken cancellationToken
    )
    {
        if (memberIds.Count == 0)
        {
            return ([], []);
        }

        var snapshots = await _dbContext
            .MarketTradeSnapshots.AsNoTracking()
            .Where(s => memberIds.Contains(s.SymbolId) && s.TimeFrame == query.TimeFrame)
            .ToDictionaryAsync(s => s.SymbolId, cancellationToken);

        var signalRows = await _dbContext
            .LatestSignals.AsNoTracking()
            .Where(s => memberIds.Contains(s.SymbolId))
            .ToListAsync(cancellationToken);

        var signals = signalRows
            .GroupBy(r => r.SymbolId)
            .ToDictionary(g => g.Key, g => g.Average(r => r.LastValue));

        return (snapshots, signals);
    }
}
