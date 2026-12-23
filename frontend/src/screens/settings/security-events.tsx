"use client";

import { keepPreviousData, useQuery } from "@tanstack/react-query";
import { useState } from "react";
import { QueryState } from "@/components/query-state";
import { alarmingEvents, eventColumns } from "@/components/settings/iam";
import {
  Alert,
  type Column,
  DataTable,
  DateRange,
  EmptyState,
  PageHeader,
  Select,
  TextLink,
} from "@/components/ui";
import { ScreenLink, useCan } from "@/components/workspace/workspace";
import { type SecurityEvent, securityEvents } from "@/lib/api/settings/users";
import { addDays, startOfDay, today } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";

/** The most the backend sends at once. */
const most = 1000;

export default function SecurityEventsScreen() {
  const [period, setPeriod] = useState(() => ({ from: addDays(today(), -6), to: today() }));
  const [show, setShow] = useState("");
  const canSeeUsers = useCan("core.users.view");
  const events = useQuery({
    queryKey: ["iam", "events", period],
    queryFn: () =>
      securityEvents({
        from: period.from ? startOfDay(period.from) : undefined,
        to: period.to ? startOfDay(addDays(period.to, 1)) : undefined,
        take: most,
      }),
    placeholderData: keepPreviousData,
  });
  const who: Column<SecurityEvent> = {
    accessorKey: "userName",
    header: msg("user.one"),
    cell: ({ row: { original: e } }) =>
      e.userId && canSeeUsers ? (
        <TextLink asChild>
          <ScreenLink href={`/settings/users/${e.userId}`}>{e.userName}</ScreenLink>
        </TextLink>
      ) : (
        e.userName
      ),
  };
  const [when, what, ...rest] = eventColumns;
  const columns = [when, who, what, ...rest, { accessorKey: "ip", header: msg("event.ip") }].filter(
    (c): c is Column<SecurityEvent> => !!c,
  );
  return (
    <>
      <PageHeader title={msg("menu.core.security_events")} description={msg("event.intro")} />
      <QueryState query={events}>
        {(rows) => {
          const kinds = [...new Set(rows.map((e) => e.kind))].sort();
          const shown = rows.filter((e) =>
            show === "alarming" ? alarmingEvents.includes(e.kind) : !show || e.kind === show,
          );
          return (
            <div className="space-y-4">
              {rows.length === most && <Alert>{msg("event.tooMany")}</Alert>}
              <DataTable
                label={msg("menu.core.security_events")}
                columns={columns}
                rows={shown}
                rowId={(e) => `${e.at} ${e.kind} ${e.userName} ${e.detail}`}
                toolbar={
                  <>
                    <DateRange value={period} onChange={setPeriod} />
                    <Select
                      aria-label={msg("event.what")}
                      value={show}
                      onChange={(e) => setShow(e.target.value)}
                    >
                      <option value="">{msg("event.all")}</option>
                      <option value="alarming">{msg("event.alarming")}</option>
                      {kinds.map((k) => (
                        <option key={k} value={k}>
                          {msg(`event.${k}`)}
                        </option>
                      ))}
                      {/* Chosen earlier, but not in this period. */}
                      {show && show !== "alarming" && !kinds.some((k) => k === show) && (
                        <option value={show}>{msg(`event.${show as SecurityEvent["kind"]}`)}</option>
                      )}
                    </Select>
                  </>
                }
                empty={<EmptyState title={msg("event.none")} />}
              />
            </div>
          );
        }}
      </QueryState>
    </>
  );
}
