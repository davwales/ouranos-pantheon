using Ardalis.GuardClauses;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Ouranos.Pantheon.Modules.Plutus.Features.Signals.GetSymbolSignals.Schemas;
using Ouranos.Pantheon.Modules.Plutus.Features.Signals.Shared;
using Ouranos.Pantheon.Modules.Plutus.Shared.Database;
using Ouranos.Pantheon.Modules.Plutus.Shared.Domain.Signals;
using Ouranos.Pantheon.Modules.Shared.Contract.Application;

namespace Ouranos.Pantheon.Modules.Plutus.Features.Signals.GetSymbolSignals;

public sealed class GetSymbolSignalsHandler
    : IPantheonHandler<GetSymbolSignalsInput, GetSymbolSignalsResponse>
{
    private readonly PlutusDbContext _dbContext;
    private readonly ILogger<GetSymbolSignalsHandler> _logger;
    private readonly IReadOnlyDictionary<SignalType, ISignalComputer> _computers;

    public GetSymbolSignalsHandler(
        ILogger<GetSymbolSignalsHandler> logger,
        PlutusDbContext dbContext,
        IEnumerable<ISignalComputer> computers
    )
    {
        Guard.Against.Null(logger);
        Guard.Against.Null(dbContext);

        _logger = logger;
        _dbContext = dbContext;
        _computers = computers.ToDictionary(c => c.Type);
    }

    public async Task<GetSymbolSignalsResponse> Handle(
        GetSymbolSignalsInput input,
        CancellationToken cancellationToken = default
    )
    {
        _logger.LogTrace("Attempting to handle get symbol signals query '{@query}'.", input);
        cancellationToken.ThrowIfCancellationRequested();

        var symbol = await _dbContext
            .Symbols.AsNoTracking()
            .FirstOrDefaultAsync(s => s.Id == input.SymbolId, cancellationToken);

        Guard.Against.NotFound(input.SymbolId, symbol);

        var latestRows = await _dbContext
            .LatestSignals.AsNoTracking()
            .Where(s => s.SymbolId == input.SymbolId)
            .ToListAsync(cancellationToken);

        IEnumerable<LatestSignal> filteredRows = latestRows;
        if (input.Intent is { } intent)
        {
            var matchingTypes = _computers
                .Values.Where(c => c.Intents.Any(i => (i & intent) != 0))
                .Select(c => c.Type)
                .ToHashSet();

            filteredRows = latestRows.Where(r => matchingTypes.Contains(r.SignalType));
        }

        var signalResponses = filteredRows
            .Where(r => _computers.ContainsKey(r.SignalType))
            .Select(r => ToSignalResponse(r.SignalType, r.LastValue))
            .ToList();

        _logger.LogDebug("Successfully handled get symbol signals query.");
        return new GetSymbolSignalsResponse(
            symbol.Id,
            symbol.Name,
            signalResponses,
            SignalClassifier.Summarize([.. signalResponses.Select(s => (s.Value, s.Intents))])
        );
    }

    private SignalResponse ToSignalResponse(SignalType type, decimal value)
    {
        var computer = _computers[type];
        return new SignalResponse(
            type.ToString(),
            computer.Label,
            computer.Description,
            computer.Intents,
            value,
            SignalClassifier.Direction(value),
            SignalClassifier.Strength(value)
        );
    }
}
