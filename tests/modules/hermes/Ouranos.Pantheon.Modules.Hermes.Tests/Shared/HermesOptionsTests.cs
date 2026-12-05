using Microsoft.Extensions.Configuration;
using Ouranos.Pantheon.Modules.Hermes.Shared;
using Ouranos.Pantheon.Modules.Shared.Contract.Infra.OuranosMachineLearning;

namespace Ouranos.Pantheon.Modules.Hermes.Tests.Shared;

public sealed class HermesOptionsTests
{
    [Theory]
    [InlineData(0, HermesOptions.DefaultCompactionMaxInputCharacters)]
    [InlineData(-5, HermesOptions.DefaultCompactionMaxInputCharacters)]
    [InlineData(1234, 1234)]
    public void EffectiveCompactionMaxInputCharacters_WhenConfigured_ShouldFallBackToDefaultWhenNotPositive(
        int configured,
        int expected
    )
    {
        // Arrange
        var options = new HermesOptions() with { CompactionMaxInputCharacters = configured };

        // Act
        var result = options.EffectiveCompactionMaxInputCharacters;

        // Assert
        result.ShouldBe(expected);
    }

    [Fact]
    public void Constructor_WhenParameterless_ShouldUseDefaultCompactionMaxInputCharacters()
    {
        // Arrange
        var options = new HermesOptions();

        // Act
        var result = options.CompactionMaxInputCharacters;

        // Assert
        result.ShouldBe(HermesOptions.DefaultCompactionMaxInputCharacters);
    }

    [Fact]
    public void Constructor_WhenParameterless_ShouldNameConversationsWithThePlatformDefaultModel()
    {
        // Arrange
        var options = new HermesOptions();

        // Act
        var result = options.EffectiveConversationNameModel;

        // Assert
        result.ShouldBe(ModelDefaults.ModelName);
    }

    [Fact]
    public void EffectiveConversationNameModel_WhenBoundFromConfiguration_ShouldUseTheConfiguredModel()
    {
        // Arrange
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    [$"{HermesOptions.SectionName}:ConversationNameModel"] = "configured-model",
                }
            )
            .Build();

        // Act
        var options = configuration.GetSection(HermesOptions.SectionName).Get<HermesOptions>();

        // Assert
        options.ShouldNotBeNull().EffectiveConversationNameModel.ShouldBe("configured-model");
        options.EffectiveConversationNameSystemPrompt.ShouldBe(
            HermesOptions.DefaultConversationNameSystemPrompt
        );
    }

    [Theory]
    [InlineData("", ModelDefaults.ModelName)]
    [InlineData(" ", ModelDefaults.ModelName)]
    [InlineData("other-model", "other-model")]
    public void EffectiveConversationNameModel_WhenConfigured_ShouldFallBackToDefaultWhenBlank(
        string configured,
        string expected
    )
    {
        // Arrange
        var options = new HermesOptions() with { ConversationNameModel = configured };

        // Act
        var result = options.EffectiveConversationNameModel;

        // Assert
        result.ShouldBe(expected);
    }

    [Theory]
    [InlineData("", HermesOptions.DefaultConversationNameSystemPrompt)]
    [InlineData("Name it.", "Name it.")]
    public void EffectiveConversationNameSystemPrompt_WhenConfigured_ShouldFallBackToDefaultWhenBlank(
        string configured,
        string expected
    )
    {
        // Arrange
        var options = new HermesOptions() with { ConversationNameSystemPrompt = configured };

        // Act
        var result = options.EffectiveConversationNameSystemPrompt;

        // Assert
        result.ShouldBe(expected);
    }

    [Theory]
    [InlineData(0, HermesOptions.DefaultConversationNameMaxInputCharacters)]
    [InlineData(-1, HermesOptions.DefaultConversationNameMaxInputCharacters)]
    [InlineData(500, 500)]
    public void EffectiveConversationNameMaxInputCharacters_WhenConfigured_ShouldFallBackToDefaultWhenNotPositive(
        int configured,
        int expected
    )
    {
        // Arrange
        var options = new HermesOptions() with { ConversationNameMaxInputCharacters = configured };

        // Act
        var result = options.EffectiveConversationNameMaxInputCharacters;

        // Assert
        result.ShouldBe(expected);
    }

    [Theory]
    [InlineData(0, HermesOptions.DefaultConversationNameMaxTokens)]
    [InlineData(-1, HermesOptions.DefaultConversationNameMaxTokens)]
    [InlineData(256, 256)]
    public void EffectiveConversationNameMaxTokens_WhenConfigured_ShouldFallBackToDefaultWhenNotPositive(
        int configured,
        int expected
    )
    {
        // Arrange
        var options = new HermesOptions() with { ConversationNameMaxTokens = configured };

        // Act
        var result = options.EffectiveConversationNameMaxTokens;

        // Assert
        result.ShouldBe(expected);
    }
}
