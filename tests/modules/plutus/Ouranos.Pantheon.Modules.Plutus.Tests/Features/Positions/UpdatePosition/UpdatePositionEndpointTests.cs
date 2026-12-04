using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.OutputCaching;
using Ouranos.Pantheon.Modules.Plutus.Features.Positions.UpdatePosition;
using Ouranos.Pantheon.Modules.Plutus.Features.Positions.UpdatePosition.Schemas;
using Ouranos.Pantheon.Modules.Plutus.Features.Strategies.Shared;
using Ouranos.Pantheon.Modules.Plutus.Shared.Domain.Positions;
using Ouranos.Pantheon.Modules.Shared.Contract.Application.Common;
using Ouranos.Pantheon.Modules.Shared.Contract.Domain;
using Wolverine;

namespace Ouranos.Pantheon.Modules.Plutus.Tests.Features.Positions.UpdatePosition;

public sealed class UpdatePositionEndpointTests
{
    private readonly IMessageBus _bus = Substitute.For<IMessageBus>();
    private readonly IOutputCacheStore _outputCacheStore = Substitute.For<IOutputCacheStore>();

    [Fact]
    public async Task Handle_WhenCalled_ShouldReturnOk()
    {
        // Arrange
        var ct = CancellationToken.None;
        var positionId = new Id<Position>(Guid.NewGuid().ToString());
        var body = new UpdatePositionBody(200.00m, 5m, null);
        var expected = new IdResponse<Position>(new Id<Position>(Guid.NewGuid().ToString()));

        _bus.InvokeAsync<IdResponse<Position>>(Arg.Any<object>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(expected));

        // Act
        var result = await UpdatePositionEndpoint.Handle(
            positionId,
            body,
            _bus,
            _outputCacheStore,
            ct
        );

        // Assert
        result.ShouldBeOfType<Ok<IdResponse<Position>>>();
        await _outputCacheStore.Received(1).EvictByTagAsync(RecommendationCache.AllTag, ct);
        await _bus.Received(1)
            .InvokeAsync<IdResponse<Position>>(Arg.Any<UpdatePositionInput>(), ct);
    }
}
