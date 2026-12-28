"use client";

import { type QueryClient, useQueryClient } from "@tanstack/react-query";
import { type ComponentProps, useEffect } from "react";
import { type Notification, notificationsApi } from "@/lib/api/settings/notifications";
import { formatDate, today } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { ScreenLink } from "./workspace/workspace";

type MessageId = Parameters<typeof msg>[0];

/** Everything about notifications is loaded under this key. */
export const notificationsKey = ["iam", "notifications"];

const decisions = ["waiting", "approved", "rejected", "returned"];

/** What happened, in one line. The backend sends only what it is about. */
export function noticeText({ category, kind, recordType, number, name }: Notification): string {
  if (category === "Tickets") {
    return [msg(`notification.${kind}` as MessageId, { number }), name].filter(Boolean).join(": ");
  }
  if (decisions.includes(kind)) {
    const record = msg(`notification.record.${recordType}` as MessageId);
    return msg(`notification.${kind}` as MessageId, { record, number });
  }
  return [msg(`notification.reminder.${kind}` as MessageId), number, name].filter(Boolean).join(" ");
}

/** Who, why, or by when. */
export function noticeDetail({ kind, actor, remarks, due }: Notification): string {
  if (due) return msg(due < today() ? "notification.late" : "notification.due", { date: formatDate(due) });
  const who = actor && msg(kind === "waiting" ? "notification.from" : "notification.by", { name: actor });
  return [who, remarks].filter(Boolean).join(": ");
}

const markRead = async (queries: QueryClient, ids?: string[]) => {
  await notificationsApi.read(ids);
  await queries.invalidateQueries({ queryKey: notificationsKey });
};

export function useMarkRead() {
  const queries = useQueryClient();
  return (ids?: string[]) => markRead(queries, ids);
}

/** Opens what it is about, and marks it as read. */
export function NoticeLink({
  notice,
  onClick,
  ...props
}: { notice: Notification } & Omit<ComponentProps<typeof ScreenLink>, "href">) {
  const read = useMarkRead();
  return (
    <ScreenLink
      href={notice.path}
      onClick={(event) => {
        onClick?.(event);
        // Not worth a message when it fails: it simply stays unread.
        if (!notice.readAt) read([notice.id]).catch(() => {});
      }}
      {...props}
    />
  );
}

const quietAfter = 5 * 60_000;
const inputs = ["pointerdown", "pointermove", "keydown", "wheel", "touchstart"] as const;

/**
 * Calls `ask` every so often, but only while somebody is at the page: each call to the backend counts as activity, so
 * asking on would keep a session alive that should end when its user walks away. Asks at once when they are back.
 */
export function useWhilePresent(ask: () => void, every: number) {
  useEffect(() => {
    let last = Date.now();
    const present = () => document.visibilityState === "visible" && Date.now() - last < quietAfter;
    const active = () => {
      const back = Date.now() - last >= quietAfter;
      last = Date.now();
      if (back) ask();
    };
    const timer = setInterval(() => present() && ask(), every);
    for (const name of inputs) window.addEventListener(name, active, { passive: true });
    return () => {
      clearInterval(timer);
      for (const name of inputs) window.removeEventListener(name, active);
    };
  }, [ask, every]);
}
