namespace Ouranos.Pantheon.Modules.Shared.Contract.Infra.OuranosMachineLearning.Requests;

/// <summary>
/// Edits <paramref name="Image"/> as <paramref name="Prompt"/> instructs, on an image model that
/// edits by instruction. <paramref name="ReferenceImages"/> are further images the instruction
/// can take people, objects or styles from; the prompt names every image by position, with
/// <paramref name="Image"/> as "image 1". The output keeps the image's aspect ratio.
/// </summary>
public sealed record EditImageRequest(
    string Prompt,
    byte[] Image,
    IReadOnlyList<byte[]>? ReferenceImages = null,
    string? Model = null,
    IReadOnlyList<ImageLoraRequest>? Loras = null,
    bool Previews = false
);
