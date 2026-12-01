namespace Ouranos.Pantheon.Modules.Shared.Contract.Application.Assistants;

/// <summary>
/// What a running tool reports about itself: a short <see cref="Stage"/> to show the user, how
/// far it is from 0 to 1 when it knows, and optionally a preview image of its result so far.
/// </summary>
public sealed record AssistantToolProgress(
    string Stage,
    double? Fraction = null,
    string? PreviewUrl = null
);
