using System.Text.RegularExpressions;
using Ouranos.Pantheon.Modules.Hermes.Shared.Domain.Images;
using Ouranos.Pantheon.Modules.Shared.Contract.Domain;

namespace Ouranos.Pantheon.Modules.Hermes.Features.Assistants.Scopes;

/// <summary>
/// The images a chat turn can refer to, in the order they first appear.
/// </summary>
public sealed partial class ConversationImages
{
    public static readonly ConversationImages Empty = new([], null, null);

    private readonly Dictionary<Id<GeneratedImage>, ConversationImage> _byId;

    public ConversationImages(
        IReadOnlyList<ConversationImage> images,
        ConversationImage? attached,
        ConversationImage? latest
    )
    {
        Images = images;
        Attached = attached;
        Latest = latest;
        _byId = images.ToDictionary(i => i.Id);
    }

    public IReadOnlyList<ConversationImage> Images { get; }

    /// <summary>
    /// The image the user attached to the message this turn answers, if any.
    /// </summary>
    public ConversationImage? Attached { get; }

    /// <summary>
    /// The image shown or attached last.
    /// </summary>
    public ConversationImage? Latest { get; }

    public ConversationImage? Find(Id<GeneratedImage> id)
    {
        return _byId.GetValueOrDefault(id);
    }

    /// <summary>
    /// The image the model named. The prefix and case are optional, because models drop both.
    /// </summary>
    public ConversationImage? FindByRef(string imageRef)
    {
        var match = RefPattern().Match(imageRef);
        if (!match.Success)
        {
            return null;
        }

        var wanted = $"{ConversationImage.RefPrefix}{match.Groups[1].Value.ToLowerInvariant()}";
        return Images.LastOrDefault(i => i.Ref == wanted);
    }

    /// <summary>
    /// The images <paramref name="text"/> mentions by ref, in the order it first mentions them.
    /// </summary>
    public IReadOnlyList<ConversationImage> FindMentioned(string text)
    {
        return
        [
            .. MentionPattern()
                .Matches(text)
                .Select(m => FindByRef(m.Value))
                .OfType<ConversationImage>()
                .Distinct(),
        ];
    }

    /// <summary>
    /// <paramref name="text"/> with every ref of a known image replaced by what
    /// <paramref name="replace"/> returns for it.
    /// </summary>
    public string ReplaceMentions(string text, Func<ConversationImage, string> replace)
    {
        return MentionPattern()
            .Replace(text, m => FindByRef(m.Value) is { } image ? replace(image) : m.Value);
    }

    [GeneratedRegex(@"\b(?:img_)?([0-9a-f]{6})\b", RegexOptions.IgnoreCase)]
    private static partial Regex RefPattern();

    // Prose needs the prefix: "facade" and "decade" are six hex digits too.
    [GeneratedRegex(@"\bimg_[0-9a-f]{6}\b", RegexOptions.IgnoreCase)]
    private static partial Regex MentionPattern();
}
