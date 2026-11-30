using System.ComponentModel;

namespace Ouranos.Pantheon.Modules.Hermes.Features.Assistants.Tools.AnimateImage.Schemas;

public sealed record AnimateImageArguments(
    [Description(
        "What moves and how, in English, such as \"she turns to the camera and smiles as her hair "
            + "blows in the wind\". Describe the motion and any camera movement, not the image itself."
    )]
        string Motion,
    [Description(
        "The id of the image to animate, such as \"img_3fa9c2\"; omit for the image the user attached, or else the latest image."
    )]
        string? Image
);
