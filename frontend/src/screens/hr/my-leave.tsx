"use client";

import { useQuery } from "@tanstack/react-query";
import { useState } from "react";
import { Button, PageHeader, YearSelect } from "@/components/ui";
import { leaveApi } from "@/lib/api/hr/leave";
import { today } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { LeaveDialog, LeaveYearView } from "./leave-parts";
import { LinkedQuery } from "./shared";

export default function MyLeaveScreen() {
  const [year, setYear] = useState(Number(today().slice(0, 4)));
  const [asking, setAsking] = useState(false);
  const mine = useQuery({ queryKey: ["hr", "my-leave", year], queryFn: () => leaveApi.mine(year) });
  return (
    <>
      <PageHeader
        title={msg("menu.hr.my_leave")}
        description={msg("hr.myLeave.intro")}
        actions={
          <>
            <YearSelect value={year} onChange={setYear} ahead />
            <Button disabled={!mine.data} onClick={() => setAsking(true)}>
              {msg("hr.leave.ask")}
            </Button>
          </>
        }
      />
      <LinkedQuery query={mine}>{(y) => <LeaveYearView year={y} />}</LinkedQuery>
      {asking && (
        <LeaveDialog
          onClose={() => setAsking(false)}
          onAsked={(l) => setYear(Number(l.from.slice(0, 4)))} // where it is listed
        />
      )}
    </>
  );
}
