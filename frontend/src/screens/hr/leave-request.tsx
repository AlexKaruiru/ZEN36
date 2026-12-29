"use client";

import { useQuery } from "@tanstack/react-query";
import { useEffect } from "react";
import { ApprovalActions, approvalFacts } from "@/components/approval-actions";
import { QueryState } from "@/components/query-state";
import { Card, CardBody, Facts, PageHeader } from "@/components/ui";
import { ScreenLink, useCan, useScreenTab, useWorkspace } from "@/components/workspace/workspace";
import { type LeaveRequest, leaveApi } from "@/lib/api/hr/leave";
import { formatDateTime, formatNumber, today } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { same } from "@/lib/text";
import { CancelLeave, LeaveBadge, leaveDates } from "./leave-parts";
import { paths, refresh } from "./shared";

export default function LeaveRequestScreen() {
  const id = useScreenTab().params.id ?? "";
  const leave = useQuery({ queryKey: ["hr", "leave-one", id], queryFn: () => leaveApi.request(id) });
  return <QueryState query={leave}>{(l) => <LeavePage leave={l} />}</QueryState>;
}

function LeavePage({ leave }: { leave: LeaveRequest }) {
  const { setTitle } = useScreenTab();
  useEffect(() => setTitle(leave.number), [setTitle, leave.number]);
  const { userName } = useWorkspace();
  const manages = useCan("hr.leave.manage");
  const seesAll = useCan("hr.leave.view");
  const open = !leave.cancelledAt && leave.status !== "Rejected";
  // Their own, as far as this screen can tell; the backend has the last word.
  const own = same(leave.createdBy, userName) || !seesAll;
  const year = Number(leave.from.slice(0, 4));
  return (
    <>
      <PageHeader
        title={
          <span className="flex items-center gap-3">
            {leave.number}
            <LeaveBadge leave={leave} />
          </span>
        }
        description={`${leave.employeeName}, ${leave.typeName}`}
        actions={
          <>
            {open && (manages || (own && leave.from > today())) && <CancelLeave leave={leave} />}
            {open && (
              <ApprovalActions
                name={leave.number}
                record={leave}
                permission="hr.leave.approve"
                effect={msg("hr.leave.approveBody", { days: formatNumber(leave.days) })}
                rejectEffect={msg("hr.leave.rejectBody")}
                approve={(remarks) => leaveApi.decide(leave.id, "approve", remarks)}
                reject={(remarks) => leaveApi.decide(leave.id, "reject", remarks)}
                refresh={refresh}
              />
            )}
          </>
        }
      />
      <Card>
        <CardBody>
          <Facts
            items={[
              {
                label: msg("hr.employee.one"),
                value: seesAll ? (
                  <ScreenLink
                    className="text-primary underline"
                    href={`${paths.balances}/${encodeURIComponent(leave.employeeCode)}`}
                  >
                    {leave.employeeName}
                  </ScreenLink>
                ) : (
                  leave.employeeName
                ),
              },
              { label: msg("hr.leave.type"), value: leave.typeName },
              { label: msg("hr.leave.dates"), value: leaveDates(leave) },
              { label: msg("hr.leave.days"), value: `${formatNumber(leave.days)} (${year})` },
              { label: msg("hr.leave.reason"), value: leave.reason, wide: true },
              ...approvalFacts(leave),
              { label: msg("hr.leave.cancelledBy"), value: leave.cancelledBy },
              {
                label: msg("hr.leave.cancelledAt"),
                value: leave.cancelledAt && formatDateTime(leave.cancelledAt),
              },
              { label: msg("hr.leave.cancelReason"), value: leave.cancelReason },
            ]}
          />
        </CardBody>
      </Card>
    </>
  );
}
