namespace Ouranos.Pantheon.Modules.Shared.Contract.Infra.OuranosMachineLearning.Dtos;

/// <summary>
/// The generation moved to a new stage.
/// </summary>
public sealed record ImageGenerationStatusDto(ImageGenerationStage Stage) : ImageGenerationEventDto;
