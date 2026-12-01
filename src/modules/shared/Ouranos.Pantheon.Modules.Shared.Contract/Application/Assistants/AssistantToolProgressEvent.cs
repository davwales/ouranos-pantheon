namespace Ouranos.Pantheon.Modules.Shared.Contract.Application.Assistants;

/// <summary>
/// Progress of the running tool call <see cref="CallId"/>, sent between the call and its result.
/// It only describes the moment, so it is never stored.
/// </summary>
public sealed record AssistantToolProgressEvent(string CallId, AssistantToolProgress Progress)
    : AssistantEvent;
