namespace Ouranos.Pantheon.Modules.Shared.Contract.Infra.OuranosMachineLearning.Requests;

/// <summary>
/// Turns <paramref name="Image"/> into a short clip that starts from it, moving as
/// <paramref name="Prompt"/> describes. <paramref name="Model"/> is an image-to-video model; the
/// clip comes back as an animated image. Null <paramref name="Frames"/> uses the model's default.
/// </summary>
public sealed record AnimateImageRequest(
    string Prompt,
    byte[] Image,
    string Model,
    int? Frames = null,
    bool Previews = false
);
