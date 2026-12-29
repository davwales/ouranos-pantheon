using Ouranos.Pantheon.Modules.Plutus.Shared.Domain.Symbols;
using Ouranos.Pantheon.Modules.Shared.Contract.Domain;

namespace Ouranos.Pantheon.Modules.Plutus.Features.Forecasts.GetForecastEfficacy.Schemas;

/// <summary>The forecasts scored together as one row.</summary>
internal sealed record ForecastEfficacyGroup
{
    public required Id<Symbol> SymbolId { get; init; }

    public required string ModelName { get; init; }

    public required int HorizonDays { get; init; }
}
