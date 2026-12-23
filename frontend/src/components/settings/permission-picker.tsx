"use client";

import { ChevronDown } from "lucide-react";
import { msg } from "@/lib/i18n/msg";
import {
  actionName,
  areaName,
  groupPermissions,
  type PermissionModule,
  splitPermission,
  togglePermission,
} from "@/lib/permissions";
import { modules } from "@/lib/screens";
import { Card, Checkbox } from "../ui";

export const moduleName = (code: string) => (modules[code] ? msg(modules[code].title) : code);

/** Ticks per module: a whole module at once, or per area what people may do there. */
export function PermissionPicker({
  available,
  chosen,
  onChange,
}: {
  available: string[];
  chosen: ReadonlySet<string>;
  onChange: (chosen: Set<string>) => void;
}) {
  return (
    <div className="space-y-3">
      {groupPermissions(available).map((module) => (
        <ModuleTicks key={module.code} module={module} chosen={chosen} onChange={onChange} />
      ))}
    </div>
  );
}

function ModuleTicks({
  module,
  chosen,
  onChange,
}: {
  module: PermissionModule;
  chosen: ReadonlySet<string>;
  onChange: (chosen: Set<string>) => void;
}) {
  const count = module.permissions.filter((p) => chosen.has(p)).length;
  const all = count === module.permissions.length;
  const name = moduleName(module.code);
  const whole = () => {
    const next = new Set(chosen);
    for (const p of module.permissions) {
      if (all) next.delete(p);
      else next.add(p);
    }
    onChange(next);
  };
  return (
    <Card>
      <details className="group">
        <summary className="flex cursor-pointer list-none items-center gap-3 px-4 py-3 pointer-coarse:py-4 [&::-webkit-details-marker]:hidden">
          <ChevronDown
            className="size-4 shrink-0 text-muted transition-transform group-open:rotate-180"
            aria-hidden
          />
          <span className="font-medium">{name}</span>
          <span className="ml-auto text-muted text-sm">
            {msg("role.count", { count, total: module.permissions.length })}
          </span>
        </summary>
        <div className="border-line border-t px-4 py-3">
          <Checkbox
            label={msg("role.wholeModule", { module: name })}
            checked={all || (count > 0 && "indeterminate")}
            onCheckedChange={whole}
          />
          <ul className="mt-3 space-y-3">
            {module.areas.map(({ area, permissions }) => (
              <li
                key={area}
                className="grid gap-x-4 gap-y-2 border-line border-t pt-3 sm:grid-cols-[12rem_1fr]"
              >
                <span className="text-sm">{areaName(area)}</span>
                <span className="flex flex-wrap gap-x-5 gap-y-2">
                  {permissions.map((p) => (
                    <Checkbox
                      key={p}
                      label={
                        <>
                          <span className="sr-only">{areaName(area)}: </span>
                          {actionName(splitPermission(p).action)}
                        </>
                      }
                      checked={chosen.has(p)}
                      onCheckedChange={() => onChange(togglePermission(chosen, p, permissions))}
                    />
                  ))}
                </span>
              </li>
            ))}
          </ul>
        </div>
      </details>
    </Card>
  );
}
