namespace Ouranos.Pantheon.Modules.Hermes.Features.Images.UploadImage.Schemas;

/// <summary>
/// A photo the user adds to a chat. JSON carries <paramref name="Content"/> as base64.
/// </summary>
public sealed record UploadImageInput(byte[] Content, int Width, int Height);
