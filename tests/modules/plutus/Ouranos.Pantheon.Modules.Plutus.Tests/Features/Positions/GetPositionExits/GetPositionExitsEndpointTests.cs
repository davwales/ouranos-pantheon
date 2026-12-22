using Microsoft.AspNetCore.Http.HttpResults;
using Ouranos.Pantheon.Modules.Plutus.Features.Positions.GetPositionExits;
using Ouranos.Pantheon.Modules.Plutus.Features.Positions.GetPositionExits.Schemas;
using Ouranos.Pantheon.Modules.Plutus.Shared.Domain.Markets;
using Ouranos.Pantheon.Modules.Shared.Contract.Domain;
using Wolverine;

namespace Ouranos.Pantheon.Modules.Plutus.Tests.Features.Positions.GetPositionExits;

public sealed class GetPositionExitsEndpointTests
{
    private readonly IMessageBus _bus = Substitute.For<IMessageBus>();

    [Fact]
    public async Task Handle_WhenCalled_ShouldReturnOk()
    {
        // Arrange
        var ct = CancellationToken.None;
        var input = new GetPositionExitsInput(new Id<Market>(Guid.NewGuid().ToString()));
        var expected = new GetPositionExitsResponse([], 0.1m, 7);

        _bus.InvokeAsync<GetPositionExitsResponse>(Arg.Any<object>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(expected));

        // Act
        var result = await GetPositionExitsEndpoint.Handle(input, _bus, ct);

        // Assert
        result.ShouldBeOfType<Ok<GetPositionExitsResponse>>().Value.ShouldBe(expected);
        await _bus.Received(1).InvokeAsync<GetPositionExitsResponse>(input, ct);
    }
}
