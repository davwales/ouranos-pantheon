namespace Ouranos.Pantheon.Modules.Shared.Contract.Infra.OuranosMachineLearning.Images;

internal sealed record ImageGenerationProgressEvent(double TotalPercent, string? PreviewB64);
