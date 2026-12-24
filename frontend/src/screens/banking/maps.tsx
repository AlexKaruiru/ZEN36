"use client";

import { useQuery } from "@tanstack/react-query";
import { Plus } from "lucide-react";
import { type ReactNode, useState } from "react";
import { ActionDialog } from "@/components/action-dialog";
import { ChoiceSelect } from "@/components/choice-select";
import { AccountCodeSelect, accountLabel } from "@/components/ledger/account-select";
import { QueryState } from "@/components/query-state";
import {
  Alert,
  Button,
  type Column,
  DataTable,
  EmptyState,
  Field,
  Input,
  PageHeader,
  SuggestInput,
  Tabs,
} from "@/components/ui";
import {
  type BranchMap,
  bankingApi,
  type Choices,
  type GlMap,
  type RoleMap,
} from "@/lib/api/banking/banking";
import { msg } from "@/lib/i18n/msg";
import { orNull } from "@/lib/text";
import { RolesField } from "./access-dialogs";
import { accountTypes, refresh, toRoles, useChoices, useRoleMaps } from "./shared";

export default function MapsScreen() {
  return (
    <>
      <PageHeader title={msg("menu.bnk.maps")} description={msg("banking.maps.intro")} />
      <Tabs
        tabs={[
          { id: "roles", label: msg("banking.maps.roles"), content: <Roles /> },
          { id: "branches", label: msg("banking.maps.branches"), content: <Branches /> },
          { id: "gl", label: msg("banking.maps.gl"), content: <Accounts /> },
        ]}
      />
    </>
  );
}

/** One of the three lists: rows to change or remove, and a button to add one. */
function MapList<T extends { id: string }>({
  kind,
  columns,
  rows,
  name,
  form,
}: {
  kind: "branches" | "roles" | "gl";
  columns: Column<T>[];
  rows: T[];
  /** What it is a map of, in "Remove Teller?". */
  name: (map: T) => string;
  form: (map: T | undefined, onClose: () => void) => ReactNode;
}) {
  const [editing, setEditing] = useState<T | "new" | null>(null);
  const [removing, setRemoving] = useState<T | null>(null);
  return (
    <>
      <DataTable
        label={msg(`banking.maps.${kind}`)}
        columns={[
          ...columns,
          {
            id: "actions",
            header: msg("common.action"),
            enableSorting: false,
            cell: ({ row: { original: m } }) => (
              <span className="flex gap-1">
                <Button
                  variant="ghost"
                  size="sm"
                  aria-label={msg("party.edit", { name: name(m) })}
                  onClick={() => setEditing(m)}
                >
                  {msg("common.edit")}
                </Button>
                <Button
                  variant="ghost"
                  size="sm"
                  aria-label={msg("banking.maps.removeOne", { name: name(m) })}
                  onClick={() => setRemoving(m)}
                >
                  {msg("banking.maps.remove")}
                </Button>
              </span>
            ),
          },
        ]}
        rows={rows}
        rowId={(m) => m.id}
        toolbar={
          <Button onClick={() => setEditing("new")}>
            <Plus aria-hidden />
            {msg("banking.maps.add")}
          </Button>
        }
        empty={<EmptyState title={msg(`banking.maps.empty.${kind}`)} />}
      />
      {editing && form(editing === "new" ? undefined : editing, () => setEditing(null))}
      {removing && (
        <ActionDialog
          open
          onClose={() => setRemoving(null)}
          title={msg("banking.maps.removeOne", { name: name(removing) })}
          description={msg("banking.maps.removeBody")}
          submitLabel={msg("banking.maps.remove")}
          danger
          action={() => bankingApi.removeMap(kind, removing.id)}
          refresh={refresh}
        />
      )}
    </>
  );
}

const roleColumns: Column<RoleMap>[] = [
  { accessorKey: "jobTitle", header: msg("banking.job"), meta: { primary: true } },
  {
    id: "department",
    accessorFn: (m) => m.department ?? msg("banking.anyDepartment"),
    header: msg("banking.department"),
  },
  { id: "roles", accessorFn: (m) => m.roles.join(", "), header: msg("banking.roles") },
];

function Roles() {
  const maps = useRoleMaps();
  const { data: choices } = useChoices();
  return (
    <QueryState query={maps}>
      {(all) => {
        const without = jobsWithout(choices, all);
        return (
          <div className="space-y-4">
            {without.length > 0 && (
              <Alert title={msg("banking.maps.jobsWithout")}>{without.join(", ")}</Alert>
            )}
            <MapList
              kind="roles"
              columns={roleColumns}
              rows={all}
              name={(m) => m.jobTitle}
              form={(map, onClose) => <RoleDialog map={map} choices={choices} onClose={onClose} />}
            />
          </div>
        );
      }}
    </QueryState>
  );
}

/** Job titles of people who work here now that give no access yet. That can be right: a gardener needs none. */
function jobsWithout(choices: Choices | undefined, maps: RoleMap[]): string[] {
  const upper = (text: string | null | undefined) => text?.trim().toUpperCase() ?? "";
  const jobs = (choices?.staff ?? [])
    .filter(
      (s) =>
        s.isActive &&
        s.jobTitle &&
        !maps.some(
          (m) => m.jobTitle === upper(s.jobTitle) && (!m.department || m.department === upper(s.department)),
        ),
    )
    .map((s) => s.jobTitle?.trim() ?? "");
  return [...new Set(jobs)].sort((a, b) => a.localeCompare(b));
}

function RoleDialog({ map, choices, onClose }: { map?: RoleMap; choices?: Choices; onClose: () => void }) {
  const [job, setJob] = useState(map?.jobTitle ?? "");
  const [department, setDepartment] = useState(map?.department ?? "");
  const [roles, setRoles] = useState(map?.roles.join(", ") ?? "");
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={map ? msg("party.edit", { name: map.jobTitle }) : msg("banking.maps.newRole")}
      submitLabel={msg("banking.maps.save")}
      action={() =>
        bankingApi.setRoleMap({ jobTitle: job, department: orNull(department), roles: toRoles(roles) })
      }
      refresh={refresh}
    >
      {!map && (
        <div className="grid gap-4 sm:grid-cols-2">
          <Field label={msg("banking.job")} required hint={msg("banking.maps.jobHint")}>
            <SuggestInput
              suggestions={(choices?.staff ?? []).map((s) => s.jobTitle)}
              value={job}
              maxLength={100}
              onChange={(e) => setJob(e.target.value)}
            />
          </Field>
          <Field label={msg("banking.department")} hint={msg("banking.maps.departmentHint")}>
            <SuggestInput
              suggestions={(choices?.staff ?? []).map((s) => s.department)}
              value={department}
              maxLength={100}
              onChange={(e) => setDepartment(e.target.value)}
            />
          </Field>
        </div>
      )}
      <RolesField required value={roles} onChange={setRoles} />
    </ActionDialog>
  );
}

function Branches() {
  const maps = useQuery({ queryKey: ["banking", "branches"], queryFn: bankingApi.branchMaps });
  const { data: choices } = useChoices();
  const nameOf = (m: BranchMap) =>
    choices?.branches.find((b) => b.code === m.orgUnitCode)?.name ?? m.orgUnitCode;
  const columns: Column<BranchMap>[] = [
    { id: "name", accessorFn: nameOf, header: msg("banking.maps.ourBranch"), meta: { primary: true } },
    { accessorKey: "orgUnitCode", header: msg("ledger.col.code") },
    { accessorKey: "coreBranchCode", header: msg("banking.branch") },
  ];
  return (
    <QueryState query={maps}>
      {(all) => (
        <div className="space-y-4">
          {choices && (
            <Alert>
              {choices.defaultCoreBranch
                ? msg("banking.maps.default", { branch: choices.defaultCoreBranch })
                : msg("banking.maps.noDefault")}
            </Alert>
          )}
          <MapList
            kind="branches"
            columns={columns}
            rows={all}
            name={nameOf}
            form={(map, onClose) => (
              <BranchDialog map={map} name={map && nameOf(map)} choices={choices} onClose={onClose} />
            )}
          />
        </div>
      )}
    </QueryState>
  );
}

function BranchDialog({
  map,
  name,
  choices,
  onClose,
}: {
  map?: BranchMap;
  name?: string;
  choices?: Choices;
  onClose: () => void;
}) {
  const [unit, setUnit] = useState(map?.orgUnitCode ?? "");
  const [branch, setBranch] = useState(map?.coreBranchCode ?? "");
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={name ? msg("party.edit", { name }) : msg("banking.maps.newBranch")}
      submitLabel={msg("banking.maps.save")}
      action={() => bankingApi.setBranchMap({ orgUnitCode: unit, coreBranchCode: branch })}
      refresh={refresh}
    >
      {!map && (
        <Field label={msg("banking.maps.ourBranch")} required hint={msg("banking.maps.ourBranchHint")}>
          <ChoiceSelect
            options={choices?.branches}
            placeholder={msg("banking.maps.pickBranch")}
            value={unit}
            onChange={setUnit}
          />
        </Field>
      )}
      <Field label={msg("banking.branch")} required>
        <Input value={branch} maxLength={20} onChange={(e) => setBranch(e.target.value)} />
      </Field>
    </ActionDialog>
  );
}

function Accounts() {
  const maps = useQuery({ queryKey: ["banking", "glMaps"], queryFn: bankingApi.glMaps });
  const { data: choices } = useChoices();
  const columns: Column<GlMap>[] = [
    { accessorKey: "coreAccount", header: msg("banking.coreAccount"), meta: { primary: true } },
    {
      id: "account",
      accessorFn: (m) => accountLabel(choices?.accounts, m.accountCode),
      header: msg("banking.ledgerAccount"),
    },
  ];
  return (
    <QueryState query={maps}>
      {(all) => (
        <MapList
          kind="gl"
          columns={columns}
          rows={all}
          name={(m) => m.coreAccount}
          form={(map, onClose) => <AccountDialog map={map} choices={choices} onClose={onClose} />}
        />
      )}
    </QueryState>
  );
}

function AccountDialog({ map, choices, onClose }: { map?: GlMap; choices?: Choices; onClose: () => void }) {
  const [core, setCore] = useState(map?.coreAccount ?? "");
  const [account, setAccount] = useState(map?.accountCode ?? "");
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={map ? msg("party.edit", { name: map.coreAccount }) : msg("banking.maps.newAccount")}
      submitLabel={msg("banking.maps.save")}
      action={() => bankingApi.setGlMap({ coreAccount: core, accountCode: account })}
      refresh={refresh}
    >
      {!map && (
        <Field label={msg("banking.coreAccount")} required>
          <Input value={core} maxLength={40} onChange={(e) => setCore(e.target.value)} />
        </Field>
      )}
      <Field label={msg("banking.ledgerAccount")} required hint={msg("banking.maps.accountHint")}>
        <AccountCodeSelect
          accounts={choices?.accounts}
          type={accountTypes}
          value={account}
          onChange={setAccount}
        />
      </Field>
    </ActionDialog>
  );
}
