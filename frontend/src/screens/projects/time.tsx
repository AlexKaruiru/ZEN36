"use client";

import { useQuery } from "@tanstack/react-query";
import { Plus } from "lucide-react";
import { useState } from "react";
import { QueryState } from "@/components/query-state";
import { Alert, Button, DateRange, PageHeader } from "@/components/ui";
import { useWorkspace } from "@/components/workspace/workspace";
import { projectsApi, type TimeEntry } from "@/lib/api/projects/projects";
import { formatNumber, today } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { LogTimeDialog, TimeAction } from "./time-dialogs";
import { TimeTable } from "./time-table";

/** The user's own hours: written down, then sent for approval. */
export default function MyTimeScreen() {
  const { userName } = useWorkspace();
  const [range, setRange] = useState({ from: `${today().slice(0, 7)}-01`, to: today() });
  const [logging, setLogging] = useState(false);
  const [doing, setDoing] = useState<{ what: "submit" | "remove"; entries: TimeEntry[] } | null>(null);
  const projects = useQuery({ queryKey: ["prj", "time-projects"], queryFn: projectsApi.timeProjects });
  const time = useQuery({
    queryKey: ["prj", "time", "mine", range],
    queryFn: () => projectsApi.time({ ...range, person: userName }),
    enabled: range.from !== "" && range.to !== "",
    placeholderData: (before) => before, // no jumping while the dates change
  });
  const drafts = time.data?.filter((t) => t.status === "Draft") ?? [];
  const hours = time.data?.reduce((sum, t) => sum + (t.status === "Rejected" ? 0 : t.hours), 0) ?? 0;
  return (
    <>
      <PageHeader
        title={msg("menu.prj.time")}
        description={msg("prj.time.intro")}
        actions={
          <>
            {drafts.length > 0 && (
              <Button variant="secondary" onClick={() => setDoing({ what: "submit", entries: drafts })}>
                {msg("prj.time.submitAll", { count: drafts.length })}
              </Button>
            )}
            <Button disabled={!projects.data?.length} onClick={() => setLogging(true)}>
              <Plus aria-hidden />
              {msg("prj.time.log")}
            </Button>
          </>
        }
      />
      <div className="space-y-4">
        {projects.data?.length === 0 && <Alert>{msg("prj.time.noProjects")}</Alert>}
        <QueryState query={time}>
          {(entries) => (
            <TimeTable
              entries={[...entries].reverse()}
              show={["project", "status"]}
              empty={msg("prj.time.empty")}
              toolbar={
                <>
                  <DateRange value={range} onChange={setRange} />
                  <p className="self-center text-muted text-sm">
                    {msg("prj.time.total", { hours: formatNumber(hours) })}
                  </p>
                </>
              }
              actions={(t) =>
                (t.status === "Draft" || t.status === "Rejected") && (
                  <>
                    <Button
                      size="sm"
                      variant="ghost"
                      onClick={() => setDoing({ what: "remove", entries: [t] })}
                    >
                      {msg("prj.time.remove")}
                    </Button>
                    <Button
                      size="sm"
                      variant="secondary"
                      onClick={() => setDoing({ what: "submit", entries: [t] })}
                    >
                      {msg("prj.time.submit")}
                    </Button>
                  </>
                )
              }
            />
          )}
        </QueryState>
      </div>
      {logging && (
        <LogTimeDialog
          projects={projects.data ?? []}
          after={time.data?.at(-1)}
          onClose={() => setLogging(false)}
        />
      )}
      {doing && <TimeAction doing={doing.what} entries={doing.entries} onClose={() => setDoing(null)} />}
    </>
  );
}
