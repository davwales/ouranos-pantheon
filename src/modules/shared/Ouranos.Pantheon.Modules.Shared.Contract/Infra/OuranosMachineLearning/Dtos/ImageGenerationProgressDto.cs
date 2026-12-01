namespace Ouranos.Pantheon.Modules.Shared.Contract.Infra.OuranosMachineLearning.Dtos;

/// <summary>
/// How far the generation is, from 0 to 1, with the image so far when previews were requested.
/// </summary>
public sealed record ImageGenerationProgressDto(double Fraction, byte[]? Preview)
    : ImageGenerationEventDto;
