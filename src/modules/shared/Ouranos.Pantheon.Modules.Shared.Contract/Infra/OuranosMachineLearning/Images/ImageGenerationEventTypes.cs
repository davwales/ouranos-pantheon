namespace Ouranos.Pantheon.Modules.Shared.Contract.Infra.OuranosMachineLearning.Images;

/// <summary>
/// The SSE event names OuranosMl's streamed image endpoints send.
/// </summary>
internal static class ImageGenerationEventTypes
{
    public const string Status = "image_generation.status";
    public const string Progress = "image_generation.progress";
    public const string Completed = "image_generation.completed";
    public const string Done = "image_generation.done";
    public const string Error = "error";
}
