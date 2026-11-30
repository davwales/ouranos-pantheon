using Ouranos.Pantheon.Modules.Shared.Contract.Infra.OuranosMachineLearning.Requests;

namespace Ouranos.Pantheon.Modules.Shared.Contract.Infra.OuranosMachineLearning.Images;

// No size: OuranosMl then keeps the source image's aspect ratio. No strength or mask either: they
// would make OuranosMl redraw the image (img2img) instead of editing it by instruction.
internal sealed record EditImagesBody(
    string Prompt,
    string? Model,
    int N,
    string Image,
    IReadOnlyList<string> ReferenceImages,
    IReadOnlyList<ImageLoraRequest> Loras,
    bool Stream,
    bool Save,
    bool Previews
);
