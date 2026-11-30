using Microsoft.AspNetCore.Http.HttpResults;
using Ouranos.Pantheon.Modules.Hermes.Features.Images.UploadImage;
using Ouranos.Pantheon.Modules.Hermes.Features.Images.UploadImage.Schemas;
using Ouranos.Pantheon.Modules.Hermes.Shared.Domain.Images;
using Ouranos.Pantheon.Modules.Shared.Contract.Domain;
using Wolverine;

namespace Ouranos.Pantheon.Modules.Hermes.Tests.Features.Images.UploadImage;

public sealed class UploadImageEndpointTests
{
    private readonly IMessageBus _bus = Substitute.For<IMessageBus>();

    [Fact]
    public async Task Handle_WhenCalled_ShouldReturnCreated()
    {
        // Arrange
        var ct = CancellationToken.None;
        var input = new UploadImageInput([0xFF, 0xD8, 0xFF], 64, 32);
        var expected = new UploadImageResponse(new Id<GeneratedImage>(Guid.NewGuid().ToString()));

        _bus.InvokeAsync<UploadImageResponse>(Arg.Any<object>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(expected));

        // Act
        var result = await UploadImageEndpoint.Handle(input, _bus, ct);

        // Assert
        var created = result.ShouldBeOfType<Created<UploadImageResponse>>();
        created.Location.ShouldBe($"/api/hermes/images/{expected.ImageId}");
        await _bus.Received(1).InvokeAsync<UploadImageResponse>(input, ct);
    }
}
