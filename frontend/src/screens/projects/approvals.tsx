"use client";

import { useQuery } from "@tanstack/react-query";
import { useState } from "react";
import { QueryState } from "@/components/query-state";
import { Button, PageHeader, Select } from "@/components/ui";
import { projectsApi, type TimeEntry } from "@/lib/api/projects/projects";
import { addDays, today } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { TimeAction } from "./time-dialogs";
import { TimeTable } from "./time-table";

/** The team's hours that this user may approve: on their own projects, or on all with the permission. */
export default function TimeApprovalsScreen() {
  const [person, setPerson] = useState("");
  const [doing, setDoing] = useState<{ what: "approve" | "reject"; entries: TimeEntry[] } | null>(null);
  const time = useQuery({
    queryKey: ["prj", "time", "submitted"],
    queryFn: () => projectsApi.time({ from: addDays(today(), -730), to: today(), status: "Submitted" }),
    select: (all) => all.filter((t) => t.canDecide),
  });
  const people = [...new Set(time.data?.map((t) => t.person))].sort();
  const chosen = people.includes(person) ? person : ""; // theirs may all be done
  const shown = time.data?.filter((t) => !chosen || t.person === chosen) ?? [];
  return (
    <>
      <PageHeader
        title={msg("menu.prj.approvals")}
        description={msg("prj.approvals.intro")}
        actions={
          shown.length > 1 && (
            <Button onClick={() => setDoing({ what: "approve", entries: shown })}>
              {msg("prj.time.approveAll", { count: shown.length })}
            </Button>
          )
        }
      />
      <QueryState query={time}>
        {() => (
          <TimeTable
            entries={shown}
            show={["person", "project", "value"]}
            empty={msg("prj.approvals.empty")}
            toolbar={
              people.length > 1 && (
                <Select
                  aria-label={msg("prj.person")}
                  value={chosen}
                  onChange={(e) => setPerson(e.target.value)}
                >
                  <option value="">{msg("prj.everyone")}</option>
                  {people.map((p) => (
                    <option key={p}>{p}</option>
                  ))}
                </Select>
              )
            }
            actions={(t) => (
              <>
                <Button
                  size="sm"
                  variant="secondary"
                  onClick={() => setDoing({ what: "reject", entries: [t] })}
                >
                  {msg("approval.reject")}
                </Button>
                <Button size="sm" onClick={() => setDoing({ what: "approve", entries: [t] })}>
                  {msg("approval.approve")}
                </Button>
              </>
            )}
          />
        )}
      </QueryState>
      {doing && <TimeAction doing={doing.what} entries={doing.entries} onClose={() => setDoing(null)} />}
    </>
  );
}
