import { fitWithin, toUploadImageInput } from "@/app/(hermes)/_lib/photo-upload";
import { afterEach, describe, expect, it, vi } from "vitest";

describe("fitWithin", () => {
  it("WhenThePhotoIsLargerThanTheLimit_ShouldScaleItsLongestSideToTheLimit", () => {
    // Act & Assert
    expect(fitWithin(4000, 3000, 2048)).toEqual({ width: 2048, height: 1536 });
    expect(fitWithin(3000, 4000, 2048)).toEqual({ width: 1536, height: 2048 });
  });

  it("WhenThePhotoFits_ShouldKeepItsSize", () => {
    // Act & Assert
    expect(fitWithin(640, 480, 2048)).toEqual({ width: 640, height: 480 });
  });

  it("WhenThePhotoIsExtremelyNarrow_ShouldKeepAtLeastOnePixel", () => {
    // Act & Assert
    expect(fitWithin(10000, 2, 2048)).toEqual({ width: 2048, height: 1 });
  });
});

describe("toUploadImageInput", () => {
  afterEach(() => {
    vi.unstubAllGlobals();
    vi.restoreAllMocks();
  });

  function stubBitmap(width: number, height: number) {
    const bitmap = { width, height, close: vi.fn() };
    vi.stubGlobal("createImageBitmap", vi.fn().mockResolvedValue(bitmap));
    return bitmap;
  }

  it("WhenThePhotoIsLarge_ShouldReturnADownscaledJpegAsBase64", async () => {
    // Arrange
    const bitmap = stubBitmap(4000, 3000);
    const context = { fillStyle: "", fillRect: vi.fn(), drawImage: vi.fn() };
    vi.spyOn(HTMLCanvasElement.prototype, "getContext").mockReturnValue(
      context as unknown as CanvasRenderingContext2D,
    );
    const toDataURL = vi
      .spyOn(HTMLCanvasElement.prototype, "toDataURL")
      .mockReturnValue("data:image/jpeg;base64,QUJD");

    // Act
    const input = await toUploadImageInput(new File(["x"], "photo.png"));

    // Assert
    expect(input).toEqual({ content: "QUJD", width: 2048, height: 1536 });
    expect(context.drawImage).toHaveBeenCalledWith(bitmap, 0, 0, 2048, 1536);
    expect(toDataURL).toHaveBeenCalledWith("image/jpeg", 0.9);
    expect(bitmap.close).toHaveBeenCalled();
  });

  it("WhenTheCanvasIsUnavailable_ShouldThrowAndReleaseThePhoto", async () => {
    // Arrange
    const bitmap = stubBitmap(64, 64);
    vi.spyOn(HTMLCanvasElement.prototype, "getContext").mockReturnValue(null);

    // Act & Assert
    await expect(toUploadImageInput(new File(["x"], "photo.png"))).rejects.toThrow(
      "This browser cannot prepare the photo.",
    );
    expect(bitmap.close).toHaveBeenCalled();
  });
});
