import { lazy } from "react";
import type { Screen } from "./screens";

/**
 * Screens the backend is ready for but nobody has built yet, so the menu can be judged at full size. Shown in development
 * only. Building one: write it in src/screens, list it in screens.ts and delete its line here.
 */
const planned: [
  path: string,
  title: Screen["title"],
  module: string,
  /** Permissions, any one of them; "" when signing in is enough. */
  needs: string,
  section?: Screen["section"],
][] = [["/settings", "menu.core.settings", "core", "core.settings.view"]];

const component = lazy(() => import("@/screens/planned"));

export const plannedScreens: Screen[] = planned.map(([path, title, module, needs, section]) => ({
  path,
  title,
  module,
  section,
  needs: needs ? needs.split(" ") : undefined,
  menu: true,
  planned: true,
  component,
}));
