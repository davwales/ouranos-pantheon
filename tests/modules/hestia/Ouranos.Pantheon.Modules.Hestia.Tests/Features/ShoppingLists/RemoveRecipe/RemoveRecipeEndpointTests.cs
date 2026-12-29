using Microsoft.AspNetCore.Http.HttpResults;
using Ouranos.Pantheon.Modules.Hestia.Features.ShoppingLists.RemoveRecipe;
using Ouranos.Pantheon.Modules.Hestia.Features.ShoppingLists.RemoveRecipe.Schemas;
using Ouranos.Pantheon.Modules.Hestia.Shared.Domain.Recipes;
using Ouranos.Pantheon.Modules.Shared.Contract.Application.Common;
using Ouranos.Pantheon.Modules.Shared.Contract.Domain;
using Wolverine;

namespace Ouranos.Pantheon.Modules.Hestia.Tests.Features.ShoppingLists.RemoveRecipe;

public sealed class RemoveRecipeEndpointTests
{
    private readonly IMessageBus _bus = Substitute.For<IMessageBus>();

    [Fact]
    public async Task Handle_WhenCalled_ShouldReturnOkWithRecipeId()
    {
        // Arrange
        var ct = CancellationToken.None;
        var recipeId = new Id<Recipe>(Guid.NewGuid().ToString());
        var expected = new IdResponse<Recipe>(recipeId);

        _bus.InvokeAsync<IdResponse<Recipe>>(Arg.Any<object>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(expected));

        // Act
        var result = await RemoveRecipeEndpoint.Handle(recipeId, _bus, ct);

        // Assert
        result.ShouldBeOfType<Ok<IdResponse<Recipe>>>();
        await _bus.Received(1)
            .InvokeAsync<IdResponse<Recipe>>(
                Arg.Is<RemoveRecipeInput>(input => input.RecipeId == recipeId),
                ct
            );
    }
}
