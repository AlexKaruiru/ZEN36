import { loadBrand } from "@/lib/brand";

/** The client's logo, also for visitors who have not signed in. The address changes with the picture, so browsers may keep it. */
export async function GET() {
  const { picture } = await loadBrand();
  if (!picture) return new Response(null, { status: 404 });
  return new Response(picture.bytes, {
    headers: { "content-type": picture.type, "cache-control": "public, max-age=31536000, immutable" },
  });
}
