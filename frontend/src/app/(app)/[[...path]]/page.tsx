import type { Metadata } from "next";
import { notFound } from "next/navigation";
import { msg } from "@/lib/i18n/msg";
import { matchScreen } from "@/lib/screens";

type Props = { params: Promise<{ path?: string[] }> };

const screenAt = async ({ params }: Props) =>
  matchScreen(`/${((await params).path ?? []).join("/")}`)?.screen;

export async function generateMetadata(props: Props): Promise<Metadata> {
  const screen = await screenAt(props);
  return screen ? { title: msg(screen.title) } : {};
}

/** Every screen's address lands here. The screens themselves live in tabs in the layout, so they survive moving around. */
export default async function ScreenPage(props: Props) {
  if (!(await screenAt(props))) notFound();
  return null;
}
