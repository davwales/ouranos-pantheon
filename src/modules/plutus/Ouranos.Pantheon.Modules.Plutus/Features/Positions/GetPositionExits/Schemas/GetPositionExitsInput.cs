using Ouranos.Pantheon.Modules.Plutus.Shared.Domain.Markets;
using Ouranos.Pantheon.Modules.Shared.Contract.Domain;

namespace Ouranos.Pantheon.Modules.Plutus.Features.Positions.GetPositionExits.Schemas;

public sealed record GetPositionExitsInput(Id<Market> MarketId);
