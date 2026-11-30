using Ouranos.Pantheon.Modules.Hermes.Shared.Domain.Images;
using Ouranos.Pantheon.Modules.Shared.Contract.Domain;

namespace Ouranos.Pantheon.Modules.Hermes.Features.Assistants.Scopes;

/// <summary>
/// An image in the chat, which the model refers to by <see cref="Ref"/>. The prompt is empty for
/// a photo the user uploaded.
/// </summary>
public sealed record ConversationImage(Id<GeneratedImage> Id, string Prompt)
{
    public const string RefPrefix = "img_";

    public const int RefLength = 6;

    public string Ref { get; } = RefOf(Id);

    /// <summary>
    /// The short id the model names an image by, such as <c>img_3fa9c2</c>. It is cut from the
    /// image's id, so it is known the moment the image exists and never changes; a whole id is
    /// more than a small model copies reliably.
    /// </summary>
    public static string RefOf(Id<GeneratedImage> id)
    {
        var hex = id.Value.Replace("-", string.Empty, StringComparison.Ordinal).ToLowerInvariant();
        return $"{RefPrefix}{(hex.Length > RefLength ? hex[..RefLength] : hex)}";
    }
}
