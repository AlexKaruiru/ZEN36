"use client";

import { useQuery, useQueryClient } from "@tanstack/react-query";
import { Bell } from "lucide-react";
import { useCallback } from "react";
import {
  NoticeLink,
  noticeDetail,
  noticeText,
  notificationsKey,
  useMarkRead,
  useWhilePresent,
} from "@/components/notifications";
import { QueryState } from "@/components/query-state";
import { Button, Menu, MenuItem, MenuLabel, MenuSeparator } from "@/components/ui";
import { ScreenLink } from "@/components/workspace/workspace";
import { notificationsApi } from "@/lib/api/settings/notifications";
import { msg } from "@/lib/i18n/msg";

const every = 30_000;
const shown = 8;

/** How many are new, the newest of them, and the way to the rest. */
export function NotificationBell() {
  const queries = useQueryClient();
  const count = useQuery({
    queryKey: [...notificationsKey, "count"],
    queryFn: notificationsApi.count,
    retry: false,
  });
  useWhilePresent(
    useCallback(() => queries.invalidateQueries({ queryKey: notificationsKey }), [queries]),
    every,
  );
  const unread = count.data?.unread ?? 0;
  return (
    <Menu
      className="w-88 max-w-[calc(100vw-1rem)]"
      trigger={
        <Button
          variant="ghost"
          size="icon"
          className="relative"
          aria-label={unread ? msg("notifications.bell", { count: unread }) : msg("notifications.bellNone")}
        >
          <Bell aria-hidden />
          {unread > 0 && (
            <span
              aria-hidden
              className="absolute top-0.5 right-0.5 min-w-4 rounded-full bg-danger px-1 text-center font-semibold text-[0.625rem] text-surface leading-4"
            >
              {unread > 99 ? "99+" : unread}
            </span>
          )}
        </Button>
      }
    >
      <Newest />
    </Menu>
  );
}

/** Loaded when the menu opens. */
function Newest() {
  const read = useMarkRead();
  const list = useQuery({
    queryKey: [...notificationsKey, "newest"],
    queryFn: () => notificationsApi.list({ unread: true, take: shown }),
    staleTime: 0,
  });
  return (
    <>
      <MenuLabel>{msg("notifications.title")}</MenuLabel>
      <QueryState query={list}>
        {(rows) =>
          rows.length === 0 ? (
            <p className="px-2.5 py-3 text-muted text-sm">{msg("notifications.nothingNew")}</p>
          ) : (
            <>
              {rows.map((n) => (
                <MenuItem key={n.id} asChild className="block">
                  <NoticeLink notice={n}>
                    <span className="block break-words font-medium">{noticeText(n)}</span>
                    <span className="line-clamp-2 block break-words text-muted text-xs">
                      {noticeDetail(n)}
                    </span>
                  </NoticeLink>
                </MenuItem>
              ))}
              <MenuSeparator />
              <MenuItem onSelect={() => read().catch(() => {})}>{msg("notifications.readAll")}</MenuItem>
            </>
          )
        }
      </QueryState>
      <MenuItem asChild>
        <ScreenLink href="/approvals">{msg("approvals.title")}</ScreenLink>
      </MenuItem>
      <MenuItem asChild>
        <ScreenLink href="/notifications">{msg("notifications.all")}</ScreenLink>
      </MenuItem>
    </>
  );
}
