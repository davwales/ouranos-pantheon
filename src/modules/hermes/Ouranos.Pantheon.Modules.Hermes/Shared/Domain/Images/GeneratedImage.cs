using Ardalis.GuardClauses;
using Ouranos.Pantheon.Modules.Shared.Contract.Domain;

namespace Ouranos.Pantheon.Modules.Hermes.Shared.Domain.Images;

/// <summary>
/// An image in a chat: one a tool drew, or a photo the user uploaded.
/// </summary>
public sealed class GeneratedImage : BaseEntity<Id<GeneratedImage>>
{
    private GeneratedImage(Id<GeneratedImage> id)
        : base(id)
    {
        Content = [];
        MediaType = string.Empty;
        Prompt = string.Empty;
        Model = string.Empty;
    }

    public byte[] Content { get; private set; }

    public string MediaType { get; private set; }

    public int Width { get; private set; }

    public int Height { get; private set; }

    /// <summary>
    /// What the image was drawn from. Empty for an uploaded photo, which is how one is told apart.
    /// </summary>
    public string Prompt { get; private set; }

    public string Model { get; private set; }

    public long? Seed { get; private set; }

    /// <summary>
    /// The image this one was edited from, or null for an image drawn from scratch. There is no
    /// foreign key: the source may be purged while the edit is still referenced.
    /// </summary>
    public Id<GeneratedImage>? SourceImageId { get; private set; }

    public static GeneratedImage Create(
        Id<GeneratedImage> id,
        byte[] content,
        string mediaType,
        int width,
        int height,
        string prompt,
        string model,
        long? seed = null,
        Id<GeneratedImage>? sourceImageId = null
    )
    {
        Guard.Against.NullOrEmpty(content);
        Guard.Against.NullOrWhiteSpace(mediaType);
        Guard.Against.NegativeOrZero(width);
        Guard.Against.NegativeOrZero(height);
        Guard.Against.NullOrWhiteSpace(prompt);
        Guard.Against.Null(model);

        return new GeneratedImage(id)
        {
            Content = content,
            MediaType = mediaType,
            Width = width,
            Height = height,
            Prompt = prompt,
            Model = model,
            Seed = seed,
            SourceImageId = sourceImageId,
        };
    }

    public static GeneratedImage CreateUploaded(
        Id<GeneratedImage> id,
        byte[] content,
        string mediaType,
        int width,
        int height
    )
    {
        Guard.Against.NullOrEmpty(content);
        Guard.Against.NullOrWhiteSpace(mediaType);
        Guard.Against.NegativeOrZero(width);
        Guard.Against.NegativeOrZero(height);

        return new GeneratedImage(id)
        {
            Content = content,
            MediaType = mediaType,
            Width = width,
            Height = height,
        };
    }
}
