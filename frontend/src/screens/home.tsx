"use client";

import { ChevronRight } from "lucide-react";
import { ApprovalsCard } from "@/components/approvals";
import { Card, CardHeader, PageHeader } from "@/components/ui";
import { BackendDown, ScreenLink, useWorkspace } from "@/components/workspace/workspace";
import { msg } from "@/lib/i18n/msg";
import { menuOf } from "@/lib/screens";

export default function HomeScreen() {
  const { access } = useWorkspace();
  return (
    <>
      <PageHeader title={msg("nav.home")} description={msg("home.intro")} />
      {access === null && <BackendDown />}
      {access && <ApprovalsCard />}
      <div className="grid items-start gap-4 sm:grid-cols-2 xl:grid-cols-3">
        {menuOf(access).map(({ code, title, icon: Icon, sections }) => (
          <Card key={code} className="overflow-hidden">
            <CardHeader
              title={
                <span className="flex items-center gap-2.5">
                  <Icon className="size-4 text-primary" aria-hidden />
                  {msg(title)}
                </span>
              }
            />
            <ul className="divide-y divide-line">
              {sections
                .flatMap((s) => s.screens)
                .slice(0, 4)
                .map((s) => (
                  <li key={s.path}>
                    <ScreenLink
                      href={s.path}
                      className="flex items-center justify-between px-4 py-3 text-sm hover:bg-subtle focus-visible:-outline-offset-2 sm:px-5"
                    >
                      {msg(s.title)}
                      <ChevronRight className="size-4 text-muted" aria-hidden />
                    </ScreenLink>
                  </li>
                ))}
            </ul>
          </Card>
        ))}
      </div>
    </>
  );
}
