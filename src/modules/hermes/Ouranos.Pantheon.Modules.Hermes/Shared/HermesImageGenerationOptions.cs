namespace Ouranos.Pantheon.Modules.Hermes.Shared;

public sealed record HermesImageGenerationOptions
{
    public const int DefaultMaxPromptLength = 1000;

    public bool IsEnabled { get; init; } = true;

    /// <summary>
    /// The OuranosMl image model; null uses OuranosMl's default. Editing needs a model that edits
    /// by instruction (Flux.2): any other redraws the image from the instruction as if it were a
    /// description.
    /// </summary>
    public string? Model { get; init; }

    /// <summary>
    /// How long an image no saved conversation references is kept, which bounds how long an
    /// unsaved chat's images outlive it.
    /// </summary>
    public TimeSpan UnsavedRetention { get; init; } = TimeSpan.FromHours(24);

    public int MaxPromptLength { get; init; } = DefaultMaxPromptLength;

    /// <summary>
    /// Shows the image as it forms while a tool draws it. Each preview is sent to the chat as it
    /// arrives, so it costs bandwidth on a slow connection.
    /// </summary>
    public bool Previews { get; init; }

    /// <summary>
    /// The largest photo a user may upload. The Interface downscales photos before sending them,
    /// so this only has to stop oversized files from other clients.
    /// </summary>
    public int MaxUploadBytes { get; init; } = 10 * 1024 * 1024;

    // The defaults are multiples of 8 near one megapixel, which SDXL- and Flux-class models are
    // trained around; a model trained at another resolution needs its own sizes.
    public HermesImageSize SquareSize { get; init; } = new(1024, 1024);

    public HermesImageSize PortraitSize { get; init; } = new(832, 1216);

    public HermesImageSize LandscapeSize { get; init; } = new(1216, 832);

    public HermesImageAnimationOptions Animation { get; init; } = new();
}
