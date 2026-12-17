// A provider receives {prompt,reference:File|null} and returns an image File.
// Register only trusted modules in source. No provider code comes from world data.
export const providers = new Map();
export function registerImageProvider(name, generate) {
  if (typeof generate !== "function") throw TypeError("generate fehlt");
  providers.set(name, generate);
}
export async function makeImage(name, prompt, reference) {
  const image = await providers.get(name)({ prompt, reference });
  if (!(image instanceof File) || !/\.(png|jpe?g|webp)$/i.test(image.name))
    throw Error("PNG, JPEG oder WebP erwartet");
  return image;
}
