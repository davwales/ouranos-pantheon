using Ouranos.Pantheon.Modules.Shared.Contract.Application.Common;

namespace Ouranos.Pantheon.Modules.Hermes.Shared.Domain.ToolSets;

/// <summary>
/// A tool set's overrides of the tool loop's limits; null keeps the shared default.
/// </summary>
public sealed record ToolLimits(
    int? MaxToolRounds = null,
    int? MaxToolCallsPerRound = null,
    int? MaxToolOutputCharacters = null
)
{
    public const int MaxRounds = 20;

    public const int MaxCallsPerRound = 20;

    public const int MinOutputCharacters = 200;

    public const int MaxOutputCharacters = 100_000;

    public static ToolLimits None { get; } = new();

    public ToolLimits Validated()
    {
        Validate(MaxToolRounds, 1, MaxRounds, "Tool rounds");
        Validate(MaxToolCallsPerRound, 1, MaxCallsPerRound, "Tool calls per round");
        Validate(
            MaxToolOutputCharacters,
            MinOutputCharacters,
            MaxOutputCharacters,
            "Tool output characters"
        );

        return this;
    }

    private static void Validate(int? value, int min, int max, string name)
    {
        if (value < min || value > max)
        {
            throw new BadRequestException($"{name} must be between {min} and {max}.");
        }
    }
}
