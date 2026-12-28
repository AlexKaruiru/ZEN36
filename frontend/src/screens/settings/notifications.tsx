"use client";

import { useQuery } from "@tanstack/react-query";
import { CheckCheck, SlidersHorizontal } from "lucide-react";
import { useState } from "react";
import { ActionDialog } from "@/components/action-dialog";
import {
  NoticeLink,
  noticeDetail,
  noticeText,
  notificationsKey,
  useMarkRead,
} from "@/components/notifications";
import { QueryState } from "@/components/query-state";
import {
  Alert,
  Badge,
  Button,
  type Column,
  DataTable,
  EmptyState,
  PageHeader,
  Segmented,
  toast,
} from "@/components/ui";
import {
  type Notification,
  type NotificationCategory,
  type NotificationDelivery,
  type NotificationPreferences,
  notificationsApi,
} from "@/lib/api/settings/notifications";
import { formatDateTime } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";

const stateOf = (n: Notification) => (n.readAt ? "read" : n.closedAt ? "closed" : "new");

const columns: Column<Notification>[] = [
  {
    accessorKey: "createdAt",
    header: msg("event.when"),
    enableGlobalFilter: false,
    cell: ({ row }) => formatDateTime(row.original.createdAt),
  },
  {
    id: "about",
    accessorFn: (n) => `${noticeText(n)} ${noticeDetail(n)}`,
    header: msg("notifications.about"),
    cell: ({ row: { original: n } }) => (
      <NoticeLink notice={n} className="group block">
        <span className="block break-words text-primary group-hover:underline">{noticeText(n)}</span>
        <span className="block break-words text-muted text-xs">{noticeDetail(n)}</span>
      </NoticeLink>
    ),
  },
  {
    id: "kind",
    accessorFn: (n) => msg(`notifications.${n.category}`),
    header: msg("notifications.kind"),
  },
  {
    id: "state",
    accessorFn: (n) => msg(`notifications.${stateOf(n)}`),
    header: msg("notifications.state"),
    cell: ({ row: { original: n } }) => (
      <Badge tone={stateOf(n) === "new" ? "warning" : "neutral"}>{msg(`notifications.${stateOf(n)}`)}</Badge>
    ),
  },
];

/** The user's own, and what they want to hear about. */
export default function NotificationsScreen() {
  const [view, setView] = useState<"unread" | "every">("unread");
  const [choosing, setChoosing] = useState(false);
  const read = useMarkRead();
  const unread = view === "unread";
  const list = useQuery({
    queryKey: [...notificationsKey, "list", unread],
    queryFn: () => notificationsApi.list({ unread, take: 500 }),
  });
  const preferences = useQuery({
    queryKey: [...notificationsKey, "preferences"],
    queryFn: notificationsApi.preferences,
  });
  return (
    <>
      <PageHeader
        title={msg("notifications.title")}
        description={msg("notifications.intro")}
        actions={
          <>
            <Button
              variant="secondary"
              onClick={() => read().catch(() => toast.error(msg("backend.down")))}
              disabled={!list.data?.some((n) => stateOf(n) === "new")}
            >
              <CheckCheck aria-hidden />
              {msg("notifications.readAll")}
            </Button>
            <Button variant="secondary" onClick={() => setChoosing(true)} disabled={!preferences.data}>
              <SlidersHorizontal aria-hidden />
              {msg("notifications.choose")}
            </Button>
          </>
        }
      />
      <QueryState query={list}>
        {(rows) => (
          <DataTable
            label={msg("notifications.title")}
            columns={columns}
            rows={rows}
            rowId={(n) => n.id}
            toolbar={
              <Segmented
                label={msg("notifications.state")}
                options={[
                  { value: "unread", label: msg("notifications.unread") },
                  { value: "every", label: msg("notifications.every") },
                ]}
                value={view}
                onChange={setView}
              />
            }
            empty={<EmptyState title={msg(unread ? "notifications.nothingNew" : "notifications.none")} />}
          />
        )}
      </QueryState>
      {choosing && preferences.data && (
        <PreferencesDialog now={preferences.data} onClose={() => setChoosing(false)} />
      )}
    </>
  );
}

const fields = {
  Approvals: "approvals",
  Decisions: "decisions",
  Reminders: "reminders",
  Tickets: "tickets",
} as const;

function PreferencesDialog({ now, onClose }: { now: NotificationPreferences; onClose: () => void }) {
  const { mailTo, ...saved } = now;
  const [wish, setWish] = useState(saved);
  // One chosen earlier stays in view, so that it can be switched off.
  const offered = (current: NotificationDelivery): NotificationDelivery[] =>
    mailTo || current === "AppAndMail" ? ["Off", "App", "AppAndMail"] : ["Off", "App"];
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={msg("notifications.choose")}
      description={msg("notifications.chooseBody")}
      submitLabel={msg("common.save")}
      action={() => notificationsApi.setPreferences(wish)}
      refresh={[notificationsKey]}
      onDone={() => toast.success(msg("notifications.saved"))}
    >
      {(Object.keys(fields) as NotificationCategory[]).map((category) => {
        const field = fields[category];
        const label = msg(`notifications.pref.${category}`);
        return (
          <div key={category} className="space-y-1.5">
            <p aria-hidden className="font-medium text-sm">
              {label}
            </p>
            <Segmented
              label={label}
              options={offered(saved[field]).map((value) => ({
                value,
                label: msg(`notifications.${value}`),
              }))}
              value={wish[field]}
              onChange={(value) => setWish({ ...wish, [field]: value })}
            />
          </div>
        );
      })}
      <Alert>{mailTo ? msg("notifications.mailTo", { to: mailTo }) : msg("notifications.noMail")}</Alert>
    </ActionDialog>
  );
}
