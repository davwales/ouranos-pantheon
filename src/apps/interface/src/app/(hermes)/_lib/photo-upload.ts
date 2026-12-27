import { type UploadImageInput } from "@/app/(hermes)/_api/hermes";

// Large enough for the image model to work from, small enough to keep a phone photo out of the
// megabytes.
export const MAX_PHOTO_SIDE = 2048;
const JPEG_QUALITY = 0.9;

export function fitWithin(
  width: number,
  height: number,
  maxSide: number,
): { width: number; height: number } {
  const scale = Math.min(1, maxSide / Math.max(width, height));
  return {
    width: Math.max(1, Math.round(width * scale)),
    height: Math.max(1, Math.round(height * scale)),
  };
}

// Redrawing the photo downscales it, applies its EXIF rotation and drops its metadata (such as
// where it was taken) before it leaves the browser.
export async function toUploadImageInput(file: File): Promise<UploadImageInput> {
  const bitmap = await createImageBitmap(file, { imageOrientation: "from-image" });
  try {
    const { width, height } = fitWithin(bitmap.width, bitmap.height, MAX_PHOTO_SIDE);
    const canvas = document.createElement("canvas");
    canvas.width = width;
    canvas.height = height;

    const context = canvas.getContext("2d");
    if (!context) {
      throw new Error("This browser cannot prepare the photo.");
    }

    // JPEG has no transparency, so a transparent PNG gets a white background, not black.
    context.fillStyle = "#fff";
    context.fillRect(0, 0, width, height);
    context.drawImage(bitmap, 0, 0, width, height);

    const dataUrl = canvas.toDataURL("image/jpeg", JPEG_QUALITY);
    return { content: dataUrl.slice(dataUrl.indexOf(",") + 1), width, height };
  } finally {
    bitmap.close();
  }
}
