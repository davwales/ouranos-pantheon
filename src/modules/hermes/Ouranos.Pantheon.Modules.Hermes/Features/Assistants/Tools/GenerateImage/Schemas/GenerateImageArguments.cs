using System.ComponentModel;

namespace Ouranos.Pantheon.Modules.Hermes.Features.Assistants.Tools.GenerateImage.Schemas;

public sealed record GenerateImageArguments(
    [Description(
        "In English. Without images: a detailed visual description of the subject, style, composition "
            + "and lighting. With images: an instruction saying only what to change or draw, such as "
            + "\"Add a tall man in a grey coat standing beside her\" or \"Make it a snowy night lit by "
            + "street lamps\". Describe anything new in detail, but never what stays the same: the image "
            + "model sees the images, and redraws whatever you describe. Name other images by id: "
            + "\"Add the man from img_3fa9c2\"."
    )]
        string Prompt,
    [Description(
        "The ids of the earlier images to work from, such as [\"img_3fa9c2\"]: first the image to "
            + "change, then any images to take people, objects or styles from. Omit to draw from scratch."
    )]
        IReadOnlyList<string>? Images,
    [Description(
        "The shape of an image drawn from scratch; omit for a square image. With images, the "
            + "result keeps the shape of the first."
    )]
        ImageOrientation? Orientation
);
