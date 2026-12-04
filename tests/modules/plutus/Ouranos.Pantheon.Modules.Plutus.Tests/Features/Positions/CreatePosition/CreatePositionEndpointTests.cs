using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.OutputCaching;
using Ouranos.Pantheon.Modules.Plutus.Features.Positions.CreatePosition;
using Ouranos.Pantheon.Modules.Plutus.Features.Positions.CreatePosition.Schemas;
using Ouranos.Pantheon.Modules.Plutus.Features.Strategies.Shared;
using Ouranos.Pantheon.Modules.Plutus.Shared.Domain.Markets;
using Ouranos.Pantheon.Modules.Plutus.Shared.Domain.Positions;
using Ouranos.Pantheon.Modules.Plutus.Shared.Domain.Symbols;
using Ouranos.Pantheon.Modules.Shared.Contract.Application.Common;
using Ouranos.Pantheon.Modules.Shared.Contract.Domain;
using Wolverine;

namespace Ouranos.Pantheon.Modules.Plutus.Tests.Features.Positions.CreatePosition;

public sealed class CreatePositionEndpointTests
{
    private readonly IMessageBus _bus = Substitute.For<IMessageBus>();
    private readonly IOutputCacheStore _outputCacheStore = Substitute.For<IOutputCacheStore>();

    [Fact]
    public async Task Handle_WhenCalled_ShouldReturnCreated()
    {
        // Arrange
        var ct = CancellationToken.None;
        var body = new CreatePositionBody(
            PositionSide.Buy,
            new Id<Market>(Guid.NewGuid().ToString()),
            new Id<Symbol>(Guid.NewGuid().ToString()),
            150.50m,
            10m
        );
        var expected = new IdResponse<Position>(new Id<Position>(Guid.NewGuid().ToString()));

        _bus.InvokeAsync<IdResponse<Position>>(Arg.Any<object>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(expected));

        // Act
        var result = await CreatePositionEndpoint.Handle(body, _bus, _outputCacheStore, ct);

        // Assert
        result.ShouldBeOfType<Created<IdResponse<Position>>>();
        await _outputCacheStore.Received(1).EvictByTagAsync(RecommendationCache.AllTag, ct);
        await _bus.Received(1)
            .InvokeAsync<IdResponse<Position>>(Arg.Any<CreatePositionInput>(), ct);
    }

    [Fact]
    public async Task Handle_WhenLinkedBuyPositionGiven_ShouldPassItToTheHandler()
    {
        // Arrange
        var ct = CancellationToken.None;
        var buyPositionId = new Id<Position>(Guid.NewGuid().ToString());
        var body = new CreatePositionBody(
            PositionSide.Sell,
            new Id<Market>(Guid.NewGuid().ToString()),
            new Id<Symbol>(Guid.NewGuid().ToString()),
            155.00m,
            10m,
            LinkedBuyPositionId: buyPositionId
        );

        _bus.InvokeAsync<IdResponse<Position>>(Arg.Any<object>(), Arg.Any<CancellationToken>())
            .Returns(
                Task.FromResult(
                    new IdResponse<Position>(new Id<Position>(Guid.NewGuid().ToString()))
                )
            );

        // Act
        await CreatePositionEndpoint.Handle(body, _bus, _outputCacheStore, ct);

        // Assert
        await _bus.Received(1)
            .InvokeAsync<IdResponse<Position>>(
                Arg.Is<CreatePositionInput>(i => i.LinkedBuyPositionId == buyPositionId),
                ct
            );
    }
}
