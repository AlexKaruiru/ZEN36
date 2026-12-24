/** Shrinks a picture until it fits `limit` characters, as a data URL. Throws when the file is not a picture. */
export async function shrinkPicture(file: Blob, limit: number, width = 720, height = 240): Promise<string> {
  const picture = await createImageBitmap(file);
  try {
    // PNG keeps a see-through background; a photo as PNG may stay too big, then it gets smaller.
    for (let scale = Math.min(1, width / picture.width, height / picture.height); ; scale *= 0.75) {
      const canvas = document.createElement("canvas");
      canvas.width = Math.max(1, Math.round(picture.width * scale));
      canvas.height = Math.max(1, Math.round(picture.height * scale));
      canvas.getContext("2d")?.drawImage(picture, 0, 0, canvas.width, canvas.height);
      const url = canvas.toDataURL("image/png");
      if (url.length <= limit) return url;
    }
  } finally {
    picture.close();
  }
}
