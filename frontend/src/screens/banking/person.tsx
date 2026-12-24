"use client";

import { useEffect, useState } from "react";
import { ChangeBadges } from "@/components/change-badges";
import { QueryState } from "@/components/query-state";
import {
  Alert,
  Button,
  Card,
  CardBody,
  EmptyState,
  Facts,
  PageHeader,
  Section,
  TextLink,
} from "@/components/ui";
import { ScreenLink, useCan, useScreenTab, useWorkspace } from "@/components/workspace/workspace";
import type { AccessKind, CoreUser } from "@/lib/api/banking/banking";
import { formatDateTime } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { AskDialog } from "./access-dialogs";
import { isOpen, paths, RequestsTable, UserBadge, useChoices, useRequests, useUsers } from "./shared";

export default function PersonScreen() {
  const code = decodeURIComponent(useScreenTab().params.id ?? "");
  const users = useUsers();
  return (
    <QueryState query={users}>
      {(all) => {
        const user = all.find((u) => u.staffCode === code);
        return user ? <PersonPage user={user} /> : <EmptyState title={msg("banking.person.missing")} />;
      }}
    </QueryState>
  );
}

function PersonPage({ user: u }: { user: CoreUser }) {
  const { setTitle } = useScreenTab();
  useEffect(() => setTitle(u.name), [setTitle, u.name]);
  const { open } = useWorkspace();
  const canAsk = useCan("bnk.access.request");
  const { data: choices } = useChoices();
  const requests = useRequests();
  const [asking, setAsking] = useState<AccessKind | null>(null);
  const staff = choices?.staff.find((s) => s.code.toUpperCase() === u.staffCode);
  const waiting = requests.data?.find((r) => r.staffCode === u.staffCode && isOpen(r));
  const active = u.status === "Active";
  return (
    <>
      <PageHeader
        title={
          <span className="flex flex-wrap items-center gap-3">
            {u.name}
            <UserBadge status={u.status} />
          </span>
        }
        description={u.staffCode}
        actions={
          canAsk &&
          requests.data &&
          !waiting &&
          (active ? (
            <>
              <Button variant="secondary" onClick={() => setAsking("Disable")}>
                {msg("banking.kind.Disable")}
              </Button>
              <Button onClick={() => setAsking("Change")}>{msg("banking.kind.Change")}</Button>
            </>
          ) : (
            staff?.isActive && (
              <Button onClick={() => setAsking("Enable")}>{msg("banking.kind.Enable")}</Button>
            )
          ))
        }
      />
      <div className="space-y-6">
        {active && choices && choices.staff.length > 0 && !staff?.isActive && (
          <Alert tone="danger">{msg(staff ? "banking.person.left" : "banking.person.unknown")}</Alert>
        )}
        {waiting && (
          <Alert title={msg("banking.person.waiting")}>
            <TextLink asChild>
              <ScreenLink href={`${paths.requests}/${encodeURIComponent(waiting.number)}`}>
                {waiting.number}
              </ScreenLink>
            </TextLink>
            : {msg(`banking.kind.${waiting.kind}`)}, {msg(`banking.request.${waiting.status}`).toLowerCase()}
          </Alert>
        )}
        <Card>
          <CardBody>
            <Facts
              items={[
                { label: msg("banking.userId"), value: u.coreUserId },
                { label: msg("banking.branch"), value: u.coreBranchCode },
                { label: msg("banking.job"), value: staff?.jobTitle },
                { label: msg("banking.department"), value: staff?.department },
                {
                  label: msg("banking.disabledAt"),
                  value: u.disabledAt && formatDateTime(u.disabledAt),
                },
                {
                  label: msg("banking.roles"),
                  value: <ChangeBadges now={u.roles} next={null} />,
                  wide: true,
                },
              ]}
            />
          </CardBody>
        </Card>
        <Section title={msg("banking.history")}>
          <QueryState query={requests}>
            {(all) => (
              <RequestsTable
                history
                requests={all.filter((r) => r.staffCode === u.staffCode)}
                empty={msg("banking.requests.empty")}
              />
            )}
          </QueryState>
        </Section>
      </div>
      {asking && (
        <AskDialog
          kind={asking}
          user={u}
          onClose={() => setAsking(null)}
          onSaved={(r) => open(`${paths.requests}/${r.number}`)}
        />
      )}
    </>
  );
}
