using System.ComponentModel;

namespace Ouranos.Pantheon.Modules.Hermes.Features.Assistants.Tools.GenerateImage.Schemas;

// Images comes before Prompt: models write arguments in order, and one that has already written
// a full scene description no longer goes back for the images it should have built on.
public sealed record GenerateImageArguments(
    [Description(
        "Decide this first. The ids of every earlier image the new picture needs, such as "
            + "[\"img_3fa9c2\"]: the image to change, and each image that shows a person, thing or place "
            + "appearing again, including photos the user shared earlier. Empty only when nothing in "
            + "the picture comes from an earlier image."
    )]
        IReadOnlyList<string>? Images,
    [Description(
        "In English. Without images: a detailed visual description of the subject, style, composition "
            + "and lighting. To change an image: only what changes, such as \"Make it a snowy night lit "
            + "by street lamps\"; never what stays the same, or it is redrawn. To reuse or combine "
            + "images: the new scene, naming what comes from which image, such as \"The woman from "
            + "img_3fa9c2 in a smoky tavern at night\" or \"Put the man from img_3fa9c2 into the place "
            + "in img_77aa01, swimming\"."
    )]
        string Prompt,
    [Description(
        "The shape of an image drawn from scratch; omit for a square image. With images, the "
            + "result keeps the shape of the first."
    )]
        ImageOrientation? Orientation
);
