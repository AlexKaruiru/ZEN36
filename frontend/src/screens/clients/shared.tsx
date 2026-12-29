import { Badge } from "@/components/ui";
import type { ClientSetup, ClientStage } from "@/lib/api/clients/clients";
import type { MessageId } from "@/lib/i18n/msg";
import { msg } from "@/lib/i18n/msg";
import { moduleName } from "@/lib/screens";

export type SetupField = keyof ClientSetup;

/** The parts of the form with their fields, in the order they are filled in. */
export const steps = {
  company: ["legalName", "industry", "country", "taxPin", "contactName", "contactPhone", "contactEmail"],
  installation: ["stack", "hosting", "webAddress", "goLive"],
  modules: ["modules"],
  money: ["currency", "timeZone", "yearStartMonth", "branches"],
  rules: [
    "approvalsRequired",
    "noApprovalIn",
    "passwordMinLength",
    "passwordExpiryDays",
    "idleTimeoutMinutes",
  ],
  systems: ["mailHost", "mailFrom", "etims", "mobileMoney", "coreBankingName", "otherSystems"],
  data: ["oldSystem", "oldSystemName", "dataToMove", "remarks"],
} satisfies Record<string, SetupField[]>;

export type StepId = keyof typeof steps;

export const stepOf = (missing: string): StepId =>
  missing.startsWith("needs:")
    ? "modules"
    : ((Object.keys(steps) as StepId[]).find((s) => (steps[s] as string[]).includes(missing)) ?? "company");

/** "Procurement needs Inventory", or the field's name. */
export function missingText(missing: string) {
  const [, module, other] = missing.split(":");
  return module && other
    ? msg("client.needs", { module: moduleName(module), other: moduleName(other) })
    : msg(`client.f.${missing}` as MessageId);
}

export const monthName = (month: number) =>
  new Intl.DateTimeFormat("en-KE", { month: "long", timeZone: "UTC" }).format(Date.UTC(2026, month - 1, 1));

/** Values that are codes, and lists of modules. */
const coded: string[] = ["stack", "hosting", "industry", "oldSystem"];
export function valueText(field: string, value: string | null | undefined): string {
  if (!value) return "–";
  if (value === "true") return msg("common.yes");
  if (value === "false") return msg("common.no");
  if (field === "stage") return msg(`client.stage.${value}` as MessageId);
  if (coded.includes(field)) return msg(`client.v.${value}` as MessageId);
  if (field === "yearStartMonth") return monthName(Number(value));
  if (field === "modules" || field === "noApprovalIn") return value.split(", ").map(moduleName).join(", ");
  return value;
}

const tones = { Preparing: "warning", Ready: "primary", Live: "success", Ended: "neutral" } as const;

export const StageBadge = ({ stage }: { stage: ClientStage }) => (
  <Badge tone={tones[stage]}>{msg(`client.stage.${stage}`)}</Badge>
);
