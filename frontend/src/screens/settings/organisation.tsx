"use client";

import { MoreHorizontal } from "lucide-react";
import { type ReactNode, useState } from "react";
import { ActionDialog } from "@/components/action-dialog";
import { QueryState } from "@/components/query-state";
import { useOrgUnits } from "@/components/settings/iam";
import {
  Badge,
  Button,
  Card,
  CardBody,
  EmptyState,
  Field,
  Input,
  Menu,
  MenuItem,
  PageHeader,
  Select,
  TreeList,
  toast,
} from "@/components/ui";
import { useCan, useWorkspace } from "@/components/workspace/workspace";
import { type OrgUnit, organisationApi } from "@/lib/api/settings/organisation";
import { msg } from "@/lib/i18n/msg";
import { toTree } from "@/lib/tree";
import { CompanyDialog } from "./company-dialog";

type Doing =
  { what: "add"; under: OrgUnit | null } | { what: "rename" | "active"; unit: OrgUnit } | { what: "papers" };

export default function OrganisationScreen() {
  const units = useOrgUnits();
  const canManage = useCan("core.org.manage");
  const [doing, setDoing] = useState<Doing | null>(null);
  const close = () => setDoing(null);
  return (
    <>
      <PageHeader title={msg("menu.core.organisation")} description={msg("org.intro")} />
      <QueryState query={units}>
        {(all) =>
          all.length === 0 ? (
            <Card>
              <EmptyState
                title={msg("org.empty")}
                description={canManage && msg("org.emptyHint")}
                action={
                  canManage && (
                    <Button onClick={() => setDoing({ what: "add", under: null })}>
                      {msg("org.addCompany")}
                    </Button>
                  )
                }
              />
            </Card>
          ) : (
            <Card>
              <CardBody>
                <TreeList
                  label={msg("menu.core.organisation")}
                  nodes={toTree(
                    all,
                    (u) => u.code,
                    (u) => u.parentCode,
                  )}
                  rowId={(u) => u.code}
                >
                  {(unit, above) => (
                    <UnitRow unit={unit}>
                      {canManage && (
                        <Menu
                          trigger={
                            <Button
                              variant="ghost"
                              size="icon"
                              aria-label={msg("org.actionsFor", { name: unit.name })}
                            >
                              <MoreHorizontal aria-hidden />
                            </Button>
                          }
                        >
                          {unit.isActive && (
                            <MenuItem onSelect={() => setDoing({ what: "add", under: unit })}>
                              {msg("org.addUnder")}
                            </MenuItem>
                          )}
                          <MenuItem onSelect={() => setDoing({ what: "rename", unit })}>
                            {msg("org.rename")}
                          </MenuItem>
                          {unit.kind === "Company" && (
                            <MenuItem onSelect={() => setDoing({ what: "papers" })}>
                              {msg("org.papers")}
                            </MenuItem>
                          )}
                          {/* Under one that is off, nothing can be switched on. */}
                          {(unit.isActive || above.every((a) => a.isActive)) && (
                            <MenuItem
                              danger={unit.isActive}
                              onSelect={() => setDoing({ what: "active", unit })}
                            >
                              {msg(unit.isActive ? "common.deactivate" : "common.activate")}
                            </MenuItem>
                          )}
                        </Menu>
                      )}
                    </UnitRow>
                  )}
                </TreeList>
              </CardBody>
            </Card>
          )
        }
      </QueryState>
      {doing?.what === "add" && <AddDialog under={doing.under} onClose={close} />}
      {doing?.what === "papers" && <CompanyDialog onClose={close} />}
      {doing?.what === "rename" && <RenameDialog unit={doing.unit} onClose={close} />}
      {doing?.what === "active" && <ActiveDialog unit={doing.unit} onClose={close} />}
    </>
  );
}

function UnitRow({ unit, children }: { unit: OrgUnit; children: ReactNode }) {
  return (
    <div className="flex min-h-11 items-center gap-3 py-1">
      <div className="flex min-w-0 flex-1 flex-wrap items-center gap-x-3 gap-y-1">
        <span className={unit.isActive ? "font-medium" : "text-muted"}>{unit.name}</span>
        <span className="text-muted text-sm">{unit.code}</span>
        <Badge tone={unit.kind === "Department" ? "neutral" : "primary"}>{msg(`org.${unit.kind}`)}</Badge>
        {!unit.isActive && <Badge tone="warning">{msg("common.inactive")}</Badge>}
      </div>
      {children}
    </div>
  );
}

const saved = (unit: OrgUnit) => toast.success(msg("party.saved", { name: unit.name }));
const refresh = [["iam", "units"]];

/** The company first; branches go under it, departments under anything. */
function AddDialog({ under, onClose }: { under: OrgUnit | null; onClose: () => void }) {
  const branches = useWorkspace().access?.branches ?? false;
  const kinds: OrgUnit["kind"][] = !under
    ? ["Company"]
    : under.kind === "Company" && branches
      ? ["Branch", "Department"]
      : ["Department"];
  const [kind, setKind] = useState(kinds[0] ?? "Department");
  const [code, setCode] = useState("");
  const [name, setName] = useState("");
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={under ? msg("org.addTo", { name: under.name }) : msg("org.addCompany")}
      submitLabel={msg("org.save")}
      action={() =>
        organisationApi.create({
          code: code.trim(),
          name: name.trim(),
          kind,
          parentCode: under?.code ?? null,
        })
      }
      refresh={refresh}
      onDone={saved}
    >
      {kinds.length > 1 && (
        <Field label={msg("org.kind")} required>
          <Select value={kind} onChange={(e) => setKind(e.target.value as OrgUnit["kind"])}>
            {kinds.map((k) => (
              <option key={k} value={k}>
                {msg(`org.${k}`)}
              </option>
            ))}
          </Select>
        </Field>
      )}
      <Field label={msg("ledger.col.name")} required>
        <Input value={name} maxLength={100} onChange={(e) => setName(e.target.value)} />
      </Field>
      <Field label={msg("ledger.col.code")} required hint={msg("org.codeHint")}>
        <Input
          value={code}
          minLength={2}
          maxLength={20}
          pattern="[A-Z0-9_\-]+"
          title={msg("org.codeHint")}
          autoComplete="off"
          onChange={(e) => setCode(e.target.value.toUpperCase())}
        />
      </Field>
    </ActionDialog>
  );
}

function RenameDialog({ unit, onClose }: { unit: OrgUnit; onClose: () => void }) {
  const [name, setName] = useState(unit.name);
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={`${msg("org.rename")}: ${unit.name}`}
      submitLabel={msg("org.saveName")}
      action={() => organisationApi.rename(unit.id, name.trim())}
      refresh={refresh}
      onDone={saved}
    >
      <Field label={msg("ledger.col.name")} required>
        <Input value={name} maxLength={100} onChange={(e) => setName(e.target.value)} />
      </Field>
    </ActionDialog>
  );
}

function ActiveDialog({ unit, onClose }: { unit: OrgUnit; onClose: () => void }) {
  const label = msg(unit.isActive ? "common.deactivate" : "common.activate");
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={`${label}: ${unit.name}`}
      description={msg(unit.isActive ? "org.deactivateBody" : "org.activateBody")}
      submitLabel={label}
      danger={unit.isActive}
      action={() => organisationApi.setActive(unit.id, !unit.isActive)}
      refresh={refresh}
      onDone={saved}
    />
  );
}
