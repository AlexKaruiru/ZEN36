import { toProblem } from "../api/problem";
import { organisationApi } from "../api/settings/organisation";
import { printing } from "./document";

/** Asked at every preview: a page may stay open for days, and an old address must not be printed. */
export async function loadLetterhead() {
  try {
    printing.company = await organisationApi.company();
  } catch (error) {
    if (toProblem(error).status !== 404) throw error; // the Java backend has no company details yet
    printing.company = {};
  }
}
