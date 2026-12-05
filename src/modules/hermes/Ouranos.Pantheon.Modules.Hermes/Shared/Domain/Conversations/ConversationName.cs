namespace Ouranos.Pantheon.Modules.Hermes.Shared.Domain.Conversations;

public static class ConversationName
{
    public const int MaxLength = 60;

    private const string TruncationMarker = "…";

    /// <summary>
    /// Turns free text, such as a message or a model's reply, into a single-line name that fits
    /// <see cref="MaxLength"/>, cut at a word boundary. Returns null when the text is blank.
    /// </summary>
    public static string? FromText(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        var name = string.Join(
            ' ',
            text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)
        );

        if (name.Length <= MaxLength)
        {
            return name;
        }

        var budget = MaxLength - TruncationMarker.Length;
        var lastSpace = name.LastIndexOf(' ', budget);
        var cut = lastSpace > 0 ? lastSpace : budget;
        return $"{name[..cut].TrimEnd()}{TruncationMarker}";
    }
}
