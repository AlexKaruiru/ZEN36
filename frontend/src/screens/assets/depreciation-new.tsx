"use client";

import { useQuery, useQueryClient } from "@tanstack/react-query";
import { useState } from "react";
import { toastSaved } from "@/components/journal-records";
import { ProblemMessage } from "@/components/problem-message";
import { QueryState } from "@/components/query-state";
import {
  Alert,
  Button,
  Card,
  CardBody,
  CardFooter,
  EmptyState,
  Facts,
  Field,
  MonthInput,
  PageHeader,
  TextLink,
} from "@/components/ui";
import { useSubmit } from "@/components/use-submit";
import { ScreenLink, useWorkspace } from "@/components/workspace/workspace";
import { assetsApi, type DepreciationPreview } from "@/lib/api/fa/assets";
import { ApiProblem } from "@/lib/api/problem";
import { formatMoney, formatMonth, today } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { RunLines } from "./run-lines";
import { paths, refresh } from "./shared";

/** Whether this is the first run, and what must be finished before it: a run may not pass a change still on its way. */
async function loadStart() {
  const [runs, adjustments, disposals] = await Promise.all([
    assetsApi.runs(),
    assetsApi.adjustments(),
    assetsApi.disposals(),
  ]);
  const unfinished = [
    ...runs.map((r) => ({ ...r, path: paths["depreciation-runs"] })),
    ...adjustments.map((a) => ({ ...a, path: paths.adjustments })),
    ...disposals.map((d) => ({ ...d, path: paths.disposals })),
  ].filter((r) => r.status !== "Rejected" && r.journalId === null);
  return { first: !runs.some((r) => r.status !== "Rejected"), unfinished };
}

export default function NewDepreciationRunScreen() {
  const start = useQuery({ queryKey: ["fa", "run-start"], queryFn: loadStart });
  return (
    <>
      <PageHeader title={msg("asset.run.new")} description={msg("asset.run.intro")} />
      <QueryState query={start}>
        {({ first, unfinished }) =>
          unfinished.length > 0 ? (
            <Alert tone="warning" title={msg("asset.run.blocked")}>
              <ul className="space-y-1">
                {unfinished.map((r) => (
                  <li key={r.id}>
                    <TextLink asChild>
                      <ScreenLink href={`${r.path}/${r.id}`}>{r.number}</ScreenLink>
                    </TextLink>
                  </li>
                ))}
              </ul>
            </Alert>
          ) : (
            <Preview first={first} />
          )
        }
      </QueryState>
    </>
  );
}

/** Nothing due is an answer here, not a failure. */
const previewOf = (month: string | undefined) =>
  assetsApi.previewRun(month).catch((error: unknown) => {
    if (error instanceof ApiProblem && error.problem.code === "fa.nothing_to_depreciate") return null;
    throw error;
  });

/** The first run may start in any month; after that they follow one another, and the backend says which is next. */
function Preview({ first }: { first: boolean }) {
  const [month, setMonth] = useState(() => `${today().slice(0, 7)}-01`);
  const ready = !first || month !== "";
  const wanted = first ? month : undefined;
  const preview = useQuery({
    queryKey: ["fa", "run-preview", wanted ?? "next"],
    queryFn: () => previewOf(wanted),
    enabled: ready,
  });
  return (
    <div className="space-y-6">
      {first && (
        <Card>
          <CardBody>
            <Field
              label={msg("asset.month")}
              required
              hint={msg("asset.run.firstHint")}
              className="sm:max-w-xs"
            >
              <MonthInput value={month} onChange={setMonth} />
            </Field>
          </CardBody>
        </Card>
      )}
      {ready && (
        <QueryState query={preview}>
          {(p) =>
            p ? (
              <Charges preview={p} />
            ) : (
              <Card>
                <EmptyState title={msg(first ? "asset.run.nothingThen" : "asset.run.nothingDue")} />
              </Card>
            )
          }
        </QueryState>
      )}
    </div>
  );
}

function Charges({ preview }: { preview: DepreciationPreview }) {
  const { busy, problem, run } = useSubmit();
  const { open } = useWorkspace();
  const queries = useQueryClient();
  const month = formatMonth(preview.month);
  const save = run(async () => {
    const saved = await assetsApi.createRun(preview.month);
    toastSaved(saved);
    for (const queryKey of refresh) queries.invalidateQueries({ queryKey });
    queries.setQueryData(["fa", "run", saved.id], saved); // its tab shows it at once
    open(`${paths["depreciation-runs"]}/${saved.id}`);
  });
  return (
    <>
      <Card>
        <form onSubmit={save}>
          <CardBody className="space-y-4">
            <Facts
              items={[
                { label: msg("asset.month"), value: month },
                { label: msg("ledger.col.total"), value: formatMoney(preview.total) },
                { label: msg("menu.fa.assets"), value: String(preview.lines.length) },
              ]}
            />
            <ProblemMessage problem={problem} />
          </CardBody>
          <CardFooter>
            <Button type="submit" loading={busy}>
              {msg("asset.run.save", { month })}
            </Button>
          </CardFooter>
        </form>
      </Card>
      <RunLines lines={preview.lines} />
    </>
  );
}
