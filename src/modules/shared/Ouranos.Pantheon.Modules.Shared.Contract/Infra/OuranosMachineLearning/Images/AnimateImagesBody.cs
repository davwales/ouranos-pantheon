namespace Ouranos.Pantheon.Modules.Shared.Contract.Infra.OuranosMachineLearning.Images;

internal sealed record AnimateImagesBody(
    string Prompt,
    string Image,
    string Model,
    int? Frames,
    bool Stream,
    bool Save,
    bool Previews
);
