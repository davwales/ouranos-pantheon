namespace Ouranos.Pantheon.Modules.Hermes.Shared;

public sealed record HermesImageAnimationOptions
{
    /// <summary>
    /// The OuranosMl image-to-video model. Animation is off while this is unset, because
    /// OuranosMl has no default video model.
    /// </summary>
    public string? Model { get; init; }

    /// <summary>
    /// The clip length in frames; null uses the model's default. Clips are stored as animated
    /// images, which grow by megabytes per second, so keep this short.
    /// </summary>
    public int? Frames { get; init; } = 49;
}
