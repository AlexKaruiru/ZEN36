import { notFound } from "next/navigation";
import { Gallery } from "./gallery";

/** Every component on one page, for developers. Not part of a customer's installation. */
export default function DesignPage() {
  if (process.env.NODE_ENV === "production") notFound();
  return <Gallery />;
}
