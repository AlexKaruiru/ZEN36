import { get, send } from "../client";
import type { components } from "../schema";

type Schemas = components["schemas"];

export type Setting = Schemas["SettingDto"];
export type Settings = Schemas["SettingsDto"];
export type SettingChange = Schemas["SettingChangeDto"];

const settings = "/v1/iam/settings";

export const settingsApi = {
  all: () => get<Settings>(settings),
  /** All or none. A value of null = back to what the settings file says. */
  change: (changes: Schemas["ChangeSettingsRequest"]["changes"]) =>
    send<Settings>("PUT", settings, { changes }),
  /** The newest first. */
  history: () => get<SettingChange[]>(`${settings}/changes`),
  decide: (id: string, decision: "approve" | "reject", remarks: string | null) =>
    send<SettingChange>("POST", `${settings}/changes/${id}/${decision}`, { remarks }),
};
