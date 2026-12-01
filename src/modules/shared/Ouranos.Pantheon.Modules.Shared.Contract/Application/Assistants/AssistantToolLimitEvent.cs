namespace Ouranos.Pantheon.Modules.Shared.Contract.Application.Assistants;

/// <summary>
/// The model asked for more tool calls after its <see cref="Rounds"/> tool rounds ran out, so
/// those calls were skipped and the reply is finished without them.
/// </summary>
public sealed record AssistantToolLimitEvent(int Rounds) : AssistantEvent;
