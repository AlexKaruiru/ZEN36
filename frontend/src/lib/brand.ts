import "server-only";
import { createHash } from "node:crypto";
import type { components } from "./api/schema";
import { msg } from "./i18n/msg";
import { backendUrl } from "./session/backend";
import { isSkin, type Skin } from "./theme/skins";

export interface Brand {
  /** The client's company; "ZEN36" while there is none. */
  name: string;
  /** Address of the picture. */
  logoUrl: string | null;
  colour: Skin | null;
}

interface Kept {
  until: number;
  brand: Brand;
  picture: { type: string; bytes: Buffer<ArrayBuffer> } | null;
}

const minute = 60_000;
const nobody: Omit<Kept, "until"> = {
  brand: { name: msg("app.title"), logoUrl: null, colour: null },
  picture: null,
};
// On globalThis: pages and API routes are bundled apart and would each have a copy of a plain variable.
const store = globalThis as { zen36Brand?: Kept };

function read({ name, logo, colour }: components["schemas"]["BrandDto"]): Omit<Kept, "until"> {
  const [, type, data] = /^data:(image\/(?:png|jpeg));base64,(.+)$/.exec(logo ?? "") ?? [];
  const picture = type && data ? { type, bytes: Buffer.from(data, "base64") } : null;
  const version = picture && createHash("sha256").update(picture.bytes).digest("hex").slice(0, 12);
  return {
    picture,
    brand: {
      name: name || nobody.brand.name,
      logoUrl: version && `/api/brand/logo?v=${version}`,
      colour: isSkin(colour) ? colour : null,
    },
  };
}

/** Whose system this is. Asked once a minute; while the backend does not answer, what was known stays. */
export async function loadBrand(): Promise<Kept> {
  const kept = store.zen36Brand;
  if (kept && kept.until > Date.now()) return kept;
  let next: Kept;
  try {
    const answer = await fetch(`${backendUrl()}/api/v1/iam/brand`, {
      cache: "no-store",
      signal: AbortSignal.timeout(2000),
    });
    if (!answer.ok) throw new Error(`iam/brand: ${answer.status}`);
    next = { ...read(await answer.json()), until: Date.now() + minute };
  } catch {
    next = { ...(kept ?? nobody), until: Date.now() + minute / 6 };
  }
  store.zen36Brand = next;
  return next;
}

/** After the company was changed here. Another web server of the same client notices within a minute. */
export const forgetBrand = () => {
  if (store.zen36Brand) store.zen36Brand.until = 0;
};
