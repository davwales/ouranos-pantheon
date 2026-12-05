using Ouranos.Pantheon.Modules.Shared.Contract.Infra.OuranosMachineLearning;
using Ouranos.Pantheon.Modules.Shared.Contract.Infra.OuranosMachineLearning.Dtos;

namespace Ouranos.Pantheon.Modules.Hermes.Shared;

/// <param name="ConversationNameModel">
/// The model that titles conversations. Chat models vary too much in how well they title, so
/// naming uses the platform default instead of the conversation's own model.
/// </param>
/// <param name="ConversationNameReasoningEffort">
/// Off by default: titling needs no deliberation, and the default model sometimes spends its
/// whole budget reasoning and returns no title.
/// </param>
/// <param name="ConversationNameMaxInputCharacters">
/// Bounds the conversation excerpt sent for naming, so a long conversation still fits the
/// model's limited context window.
/// </param>
/// <param name="ConversationNameMaxTokens">
/// Bounds the reply. Reasoning tokens count against it, so raise it along with the effort.
/// </param>
public sealed record HermesOptions(
    string ConversationNameSystemPrompt,
    string ConversationNameModel,
    ReasoningEffort? ConversationNameReasoningEffort,
    string CompactionSummaryPrompt,
    float CompactionTemperature,
    int CompactionMaxTokens,
    ReasoningEffort? CompactionReasoningEffort,
    HermesImageGenerationOptions ImageGeneration,
    int CompactionMaxInputCharacters = HermesOptions.DefaultCompactionMaxInputCharacters,
    int ConversationNameMaxInputCharacters =
        HermesOptions.DefaultConversationNameMaxInputCharacters,
    int ConversationNameMaxTokens = HermesOptions.DefaultConversationNameMaxTokens
)
{
    public const string SectionName = "Ouranos:Hermes";

    public const string DefaultConversationNameSystemPrompt = """
        You write titles for saved chat conversations.
        Read the conversation excerpt and reply with a title of at most 5 words that names its topic.
        Reply with the title only: one line, no quotes, no trailing punctuation, no explanation.
        Never answer or continue the conversation itself.
        """;

    public const int DefaultConversationNameMaxInputCharacters = 2000;

    public const int DefaultConversationNameMaxTokens = 32;

    public const string DefaultCompactionSummaryPrompt = """
        You are summarizing a conversation for context compaction.
        The conversation is with {PersonaName}: {PersonaDescription}

        Produce a structured summary with these sections:

        ### Intent
        What the user was trying to accomplish.

        ### Key Concepts
        Important facts, preferences, constraints, or decisions established.

        ### Errors & Fixes
        Any errors encountered and how they were (or weren't) resolved.

        ### User Messages
        Brief summary of each key user communication and request.

        ### Pending Tasks
        Unresolved questions, open items, or tasks not yet completed.

        ### Current Work
        What was happening at the end of the conversation.

        Be concise but thorough. The summary will replace the full history for future context.
        """;

    public const float DefaultCompactionTemperature = 0.3f;

    public const int DefaultCompactionMaxTokens = 4096;

    public const int DefaultCompactionMaxInputCharacters = 32000;

    public HermesOptions()
        : this(
            ConversationNameSystemPrompt: DefaultConversationNameSystemPrompt,
            ConversationNameModel: ModelDefaults.ModelName,
            ConversationNameReasoningEffort: ReasoningEffort.None,
            CompactionSummaryPrompt: DefaultCompactionSummaryPrompt,
            CompactionTemperature: DefaultCompactionTemperature,
            CompactionMaxTokens: DefaultCompactionMaxTokens,
            CompactionReasoningEffort: ReasoningEffort.Low,
            ImageGeneration: new HermesImageGenerationOptions(),
            CompactionMaxInputCharacters: DefaultCompactionMaxInputCharacters,
            ConversationNameMaxInputCharacters: DefaultConversationNameMaxInputCharacters,
            ConversationNameMaxTokens: DefaultConversationNameMaxTokens
        ) { }

    public string EffectiveConversationNameSystemPrompt =>
        string.IsNullOrWhiteSpace(ConversationNameSystemPrompt)
            ? DefaultConversationNameSystemPrompt
            : ConversationNameSystemPrompt;

    public string EffectiveConversationNameModel =>
        string.IsNullOrWhiteSpace(ConversationNameModel)
            ? ModelDefaults.ModelName
            : ConversationNameModel;

    public int EffectiveConversationNameMaxInputCharacters =>
        ConversationNameMaxInputCharacters <= 0
            ? DefaultConversationNameMaxInputCharacters
            : ConversationNameMaxInputCharacters;

    public int EffectiveConversationNameMaxTokens =>
        ConversationNameMaxTokens <= 0
            ? DefaultConversationNameMaxTokens
            : ConversationNameMaxTokens;

    public string EffectiveCompactionSummaryPrompt =>
        string.IsNullOrWhiteSpace(CompactionSummaryPrompt)
            ? DefaultCompactionSummaryPrompt
            : CompactionSummaryPrompt;

    public float EffectiveCompactionTemperature =>
        CompactionTemperature is < 0f or > 2f
            ? DefaultCompactionTemperature
            : CompactionTemperature;

    public int EffectiveCompactionMaxTokens =>
        CompactionMaxTokens <= 0 ? DefaultCompactionMaxTokens : CompactionMaxTokens;

    public int EffectiveCompactionMaxInputCharacters =>
        CompactionMaxInputCharacters <= 0
            ? DefaultCompactionMaxInputCharacters
            : CompactionMaxInputCharacters;
}
