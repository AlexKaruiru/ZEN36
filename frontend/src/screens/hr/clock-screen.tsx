"use client";

import { useQuery } from "@tanstack/react-query";
import { QRCodeSVG } from "qrcode.react";
import { useEffect, useState } from "react";
import { ProblemMessage } from "@/components/problem-message";
import { QueryState } from "@/components/query-state";
import { Alert, Button, Card, CardBody, EmptyState, Field, Input, PageHeader } from "@/components/ui";
import { useScreenTab } from "@/components/workspace/workspace";
import { attendanceApi, type ClockDirection, type Clocked } from "@/lib/api/hr/attendance";
import { toProblem } from "@/lib/api/problem";
import type { ProblemDetails } from "@/lib/api/types";
import { formatTime } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";

/** What a phone's camera opens: the clock page with the place and the code of this half minute. */
export const scanAddress = (origin: string, place: string, code: string) =>
  `${origin}/hr/my-attendance?place=${encodeURIComponent(place)}&code=${encodeURIComponent(code)}`;

/** For a tablet or television at the entrance: the changing code to scan, and staff number and PIN. */
export default function ClockScreen() {
  const { params, setTitle } = useScreenTab();
  const code = params.code ?? "";
  const screen = useQuery({
    queryKey: ["hr", "clock-screen", code],
    queryFn: () => attendanceApi.screen(code),
    // Again when the code changes; a tablet that was offline tries again by itself.
    refetchInterval: ({ state }) =>
      state.data?.until ? Math.max(1000, new Date(state.data.until).getTime() - Date.now() + 300) : 10_000,
    refetchIntervalInBackground: true,
  });
  const name = screen.data?.placeName;
  useEffect(() => {
    if (name) setTitle(name);
  }, [setTitle, name]);
  return (
    <QueryState query={screen}>
      {(s) => (
        <>
          <PageHeader title={s.placeName} description={msg("hr.clockScreen.stays")} />
          {screen.isError && <Alert tone="danger">{msg("hr.clockScreen.offline")}</Alert>}
          <div className="grid gap-6 lg:grid-cols-2">
            {s.code && !screen.isError && (
              <Card>
                <CardBody className="flex flex-col items-center gap-4 text-center">
                  <p className="font-medium text-lg">{msg("hr.clockScreen.scan")}</p>
                  {/* Black on white in every theme: cameras need it. */}
                  <div className="rounded-lg bg-white p-4">
                    <QRCodeSVG
                      value={scanAddress(window.location.origin, s.placeCode, s.code)}
                      title={msg("hr.clockScreen.scan")}
                      size={280}
                      className="h-auto w-full max-w-70"
                    />
                  </div>
                  <p className="text-muted">
                    {msg("hr.clockScreen.type", { place: s.placeCode })}{" "}
                    <span className="font-mono font-semibold text-ink text-xl tracking-widest">{s.code}</span>
                  </p>
                  <p className="text-muted text-sm">
                    {msg("hr.clockScreen.changes", { seconds: s.codeSeconds })}
                  </p>
                </CardBody>
              </Card>
            )}
            {s.pin && <PinPad placeCode={s.placeCode} />}
          </div>
          {!s.code && !s.pin && <EmptyState title={msg("hr.clockScreen.off")} />}
        </>
      )}
    </QueryState>
  );
}

/** Everyone uses the same tablet: what one person typed or was told is gone before the next steps up. */
function PinPad({ placeCode }: { placeCode: string }) {
  const [staffNumber, setStaffNumber] = useState("");
  const [pin, setPin] = useState("");
  const [busy, setBusy] = useState<ClockDirection | null>(null);
  const [done, setDone] = useState<Clocked | null>(null);
  const [problem, setProblem] = useState<ProblemDetails | null>(null);
  useEffect(() => {
    if (!done && !problem) return;
    const timer = setTimeout(() => {
      setDone(null);
      setProblem(null);
    }, 8000);
    return () => clearTimeout(timer);
  }, [done, problem]);
  const clock = async (direction: ClockDirection) => {
    setBusy(direction);
    setDone(null);
    setProblem(null);
    try {
      setDone(await attendanceApi.pin({ placeCode, staffNumber: staffNumber.trim(), pin, direction }));
      setStaffNumber("");
    } catch (error) {
      setProblem(toProblem(error));
    }
    setPin("");
    setBusy(null);
  };
  return (
    <Card>
      <CardBody>
        <form className="space-y-4" data-unsaved-ignore onSubmit={(e) => e.preventDefault()}>
          <p className="font-medium text-lg">{msg("hr.clockScreen.pin")}</p>
          <Field label={msg("hr.staffNo")}>
            <Input
              autoComplete="off"
              value={staffNumber}
              onChange={(e) => setStaffNumber(e.target.value)}
              className="text-lg"
            />
          </Field>
          <Field label={msg("hr.pin")}>
            <Input
              type="password"
              inputMode="numeric"
              autoComplete="one-time-code"
              maxLength={8}
              value={pin}
              onChange={(e) => setPin(e.target.value)}
              className="text-lg"
            />
          </Field>
          <div className="grid grid-cols-2 gap-3">
            {(["In", "Out"] as const).map((direction) => (
              <Button
                key={direction}
                type="button"
                size="lg"
                variant={direction === "In" ? "primary" : "secondary"}
                loading={busy === direction}
                disabled={busy !== null || !staffNumber.trim() || !pin}
                onClick={() => clock(direction)}
              >
                {msg(`hr.clock.do.${direction}`)}
              </Button>
            ))}
          </div>
          {done && (
            <Alert tone="success">
              {msg(`hr.clockScreen.done.${done.direction}`, {
                name: done.employeeName,
                time: formatTime(done.at),
              })}
            </Alert>
          )}
          <ProblemMessage problem={problem} />
        </form>
      </CardBody>
    </Card>
  );
}
