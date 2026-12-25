"use client";

import { useQuery } from "@tanstack/react-query";
import { type ReactNode, useEffect, useState } from "react";
import { ActionDialog } from "@/components/action-dialog";
import { ApprovalActions } from "@/components/approval-actions";
import { QueryState } from "@/components/query-state";
import {
  fullSettingName,
  isApproval,
  SettingField,
  settingName,
  settingProblem,
  settingText,
} from "@/components/settings/setting-field";
import {
  Alert,
  Button,
  Card,
  type Column,
  DataTable,
  EmptyState,
  PageHeader,
  StatusBadge,
  Tabs,
  toast,
} from "@/components/ui";
import { useCan, useScreenTab } from "@/components/workspace/workspace";
import { type Setting, type SettingChange, type Settings, settingsApi } from "@/lib/api/settings/settings";
import { formatDateTime } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { moduleName } from "@/lib/screens";

/** What was typed and differs from what applies, by key. */
type Draft = Record<string, string>;

const refresh = [["settings"]];

export default function SettingsScreen() {
  const settings = useQuery({ queryKey: ["settings", "all"], queryFn: settingsApi.all });
  return (
    <>
      <PageHeader
        title={msg("menu.core.settings")}
        description={[msg("settings.intro"), settings.data?.needsApproval && msg("settings.introWait")]
          .filter(Boolean)
          .join(" ")}
      />
      <QueryState query={settings}>{(all) => <Editor all={all} />}</QueryState>
    </>
  );
}

function Editor({ all }: { all: Settings }) {
  const { setUnsaved } = useScreenTab();
  const [draft, setDraft] = useState<Draft>({});
  const [reviewing, setReviewing] = useState(false);
  // Someone else may have changed a setting to the same value meanwhile.
  const changed = all.settings.filter((s) => s.key in draft && draft[s.key] !== (s.value ?? ""));
  const count = changed.length;
  const wrong = changed.some((s) => settingProblem(s, draft[s.key] ?? ""));
  useEffect(() => setUnsaved(count > 0), [count, setUnsaved]);

  const set = (s: Setting, value: string) =>
    setDraft(({ [s.key]: _, ...rest }) => (value === (s.value ?? "") ? rest : { ...rest, [s.key]: value }));
  const rows = (list: Setting[]) => (
    <Card>
      <ul className="divide-y divide-line">
        {list.map((s) => (
          <Row
            key={s.key}
            setting={s}
            lists={all}
            value={draft[s.key] ?? s.value ?? ""}
            onChange={(v) => set(s, v)}
          />
        ))}
      </ul>
    </Card>
  );
  const perModule = (list: Setting[]) =>
    [...new Set(list.map((s) => s.module))].map((code) => (
      <section key={code} aria-label={moduleName(code)} className="space-y-2">
        <h2 className="font-medium">{moduleName(code)}</h2>
        {rows(list.filter((s) => s.module === code))}
      </section>
    ));
  const approvals = all.settings.filter((s) => isApproval(s.key));
  const others = all.settings.filter((s) => !isApproval(s.key));
  const modules = others.filter((s) => s.module !== "core");
  const waiting = (list: Setting[]) => list.filter((s) => s.waiting).length;
  const tab = (id: string, name: string, list: Setting[], content: ReactNode) => ({
    id,
    label: waiting(list) > 0 ? `${name} (${waiting(list)})` : name,
    content: <div className="max-w-3xl space-y-6">{content}</div>,
  });
  const signIn = others.filter((s) => s.module === "core");
  return (
    <>
      <Tabs
        tabs={[
          tab("signIn", msg("settings.tab.signIn"), signIn, rows(signIn)),
          tab(
            "approvals",
            msg("settings.tab.approvals"),
            approvals,
            <>
              <Alert>{msg("settings.approvalsHint")}</Alert>
              {perModule(approvals)}
            </>,
          ),
          ...(modules.length > 0
            ? [tab("modules", msg("settings.tab.modules"), modules, perModule(modules))]
            : []),
          { id: "changes", label: msg("settings.tab.changes"), content: <Changes all={all} /> },
        ]}
      />
      {count > 0 && (
        <section
          aria-label={msg("settings.review")}
          className="sticky bottom-0 mt-6 flex max-w-3xl flex-wrap items-center gap-2 rounded-lg border border-line bg-surface p-3 shadow-lg"
        >
          <p className="mr-auto text-sm">
            {count === 1 ? msg("settings.unsavedOne") : msg("settings.unsaved", { count })}
          </p>
          <Button variant="secondary" onClick={() => setDraft({})}>
            {msg("settings.discard")}
          </Button>
          <Button disabled={wrong} onClick={() => setReviewing(true)}>
            {msg("settings.review")}
          </Button>
        </section>
      )}
      {reviewing && (
        <ActionDialog
          open
          onClose={() => setReviewing(false)}
          title={msg("settings.saveTitle")}
          description={msg(all.needsApproval ? "settings.saveWait" : "settings.saveNow")}
          submitLabel={msg("common.save")}
          action={() =>
            settingsApi.change(
              changed.map((s) => ({ key: s.key, value: toSend(s, (draft[s.key] ?? "").trim()) })),
            )
          }
          refresh={refresh}
          onDone={() => {
            setDraft({});
            toast.success(msg(all.needsApproval ? "settings.sent" : "settings.saved"));
          }}
        >
          <ul className="space-y-3 text-sm">
            {changed.map((s) => (
              <li key={s.key}>
                <span className="font-medium">{fullSettingName(s.key)}</span>
                <span className="block text-muted">
                  {settingText(s, s.value, all)} → {settingText(s, draft[s.key], all)}
                </span>
              </li>
            ))}
          </ul>
        </ActionDialog>
      )}
    </>
  );
}

/** Null goes back to what the settings file says, also when that changes later. */
const toSend = (s: Setting, value: string) => (value === (s.fileValue ?? "") ? null : value);

function Row({
  setting: s,
  lists,
  value,
  onChange,
}: {
  setting: Setting;
  lists: Settings;
  value: string;
  onChange: (value: string) => void;
}) {
  const canEdit = useCan("core.settings.edit");
  const [takingBack, setTakingBack] = useState(false);
  const name = fullSettingName(s.key);
  const standard = s.fileValue ?? "";
  return (
    <li className="space-y-2 p-4">
      {canEdit ? (
        <SettingField setting={s} lists={lists} value={value} onChange={onChange} />
      ) : (
        <p className="flex flex-wrap justify-between gap-x-4 text-sm">
          <span className="font-medium">{settingName(s.key)}</span>
          <span>{settingText(s, s.value, lists)}</span>
        </p>
      )}
      {(s.isChanged || value !== standard) && (
        <p className="flex flex-wrap items-center gap-x-3 text-muted text-xs">
          <span>{msg("settings.standard", { value: settingText(s, s.fileValue, lists) })}</span>
          {s.isChanged && s.changedBy && s.changedAt && (
            <span>{msg("settings.changedBy", { name: s.changedBy, date: formatDateTime(s.changedAt) })}</span>
          )}
          {canEdit && value !== standard && (
            <Button variant="ghost" size="sm" onClick={() => onChange(standard)}>
              {msg("settings.backToStandard")}
            </Button>
          )}
        </p>
      )}
      {s.waiting && (
        <div className="flex flex-wrap items-center gap-2 rounded-md bg-warning-soft p-3 text-sm">
          <p className="mr-auto">
            {msg("settings.waiting", {
              value: settingText(s, s.waiting.newValue ?? s.fileValue, lists),
              name: s.waiting.maker ?? "",
            })}
          </p>
          {canEdit && (
            <Button variant="ghost" size="sm" onClick={() => setTakingBack(true)}>
              {msg("settings.takeBack")}
            </Button>
          )}
          <ApprovalActions
            name={name}
            record={{ status: s.waiting.status, createdBy: s.waiting.maker ?? null }}
            permission="core.settings.approve"
            size="sm"
            effect={msg("settings.approveEffect")}
            rejectEffect={msg("settings.rejectEffect")}
            approve={(remarks) => settingsApi.decide(s.waiting?.id ?? "", "approve", remarks)}
            reject={(remarks) => settingsApi.decide(s.waiting?.id ?? "", "reject", remarks)}
            refresh={refresh}
          />
        </div>
      )}
      {takingBack && (
        <ActionDialog
          open
          onClose={() => setTakingBack(false)}
          title={`${msg("settings.takeBack")}: ${name}`}
          description={msg("settings.rejectEffect")}
          submitLabel={msg("settings.takeBack")}
          action={() => settingsApi.change([{ key: s.key, value: s.isChanged ? (s.value ?? null) : null }])}
          refresh={refresh}
          onDone={() => toast.success(msg("settings.takenBack", { name }))}
        />
      )}
    </li>
  );
}

/** Who changed what: decided changes stay for good. */
function Changes({ all }: { all: Settings }) {
  const history = useQuery({ queryKey: ["settings", "history"], queryFn: settingsApi.history });
  const setting = (c: SettingChange) => all.settings.find((s) => s.key === c.key);
  const columns: Column<SettingChange>[] = [
    {
      accessorKey: "createdAt",
      header: msg("event.when"),
      cell: ({ row }) => formatDateTime(row.original.createdAt),
    },
    {
      id: "setting",
      header: msg("settings.col.setting"),
      meta: { primary: true },
      accessorFn: (c) => fullSettingName(c.key),
    },
    {
      id: "from",
      header: msg("settings.col.from"),
      accessorFn: (c) => settingText(setting(c), c.oldValue, all),
    },
    {
      id: "to",
      header: msg("settings.col.to"),
      accessorFn: (c) =>
        c.newValue === null || c.newValue === undefined
          ? msg("settings.standard", { value: settingText(setting(c), setting(c)?.fileValue, all) })
          : settingText(setting(c), c.newValue, all),
    },
    { accessorKey: "maker", header: msg("approval.enteredBy") },
    {
      accessorKey: "status",
      header: msg("ledger.col.status"),
      cell: ({ row }) => <StatusBadge status={row.original.status} />,
    },
    { accessorKey: "verifiedBy", header: msg("settings.col.decidedBy") },
    { accessorKey: "remarks", header: msg("approval.remarks") },
  ];
  return (
    <QueryState query={history}>
      {(rows) => (
        <DataTable
          label={msg("settings.tab.changes")}
          columns={columns}
          rows={rows}
          rowId={(c) => c.id}
          empty={<EmptyState title={msg("settings.noChanges")} />}
        />
      )}
    </QueryState>
  );
}
