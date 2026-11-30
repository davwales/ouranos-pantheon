using System.ComponentModel;

namespace Ouranos.Pantheon.Modules.Hermes.Features.Assistants.Tools.EditImage.Schemas;

public sealed record EditImageArguments(
    [Description(
        "An instruction in English saying only what to change, such as \"Add a tall man in a grey coat "
            + "standing beside her\" or \"Make it a snowy night lit by street lamps\". Describe anything new "
            + "in detail. Never describe the scene or anything that stays the same: the image model sees "
            + "the image, and redraws whatever you describe. Name other images by id: \"Add the man "
            + "from img_3fa9c2\"."
    )]
        string Prompt,
    [Description(
        "The ids of the images to use, such as [\"img_3fa9c2\"]: first the image to change, then any "
            + "images to take people, objects or styles from. Omit for the image the user attached, or "
            + "else the latest image."
    )]
        IReadOnlyList<string>? Images
);
