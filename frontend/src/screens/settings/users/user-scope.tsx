"use client";

import { useQuery } from "@tanstack/react-query";
import { useState } from "react";
import { ActionDialog } from "@/components/action-dialog";
import { QueryState } from "@/components/query-state";
import { useOrgUnits } from "@/components/settings/iam";
import { Badge, Button, Card, CardBody, Checkbox, Section, Switch, TreeList, toast } from "@/components/ui";
import { useCan } from "@/components/workspace/workspace";
import { organisationApi, type UserScope } from "@/lib/api/settings/organisation";
import type { User } from "@/lib/api/settings/users";
import { msg } from "@/lib/i18n/msg";
import { toTree } from "@/lib/tree";

/** Which branches and departments a user sees. Only for clients with branches. */
export function UserScopeSection({ user, canChange }: { user: User; canChange: boolean }) {
  const scope = useQuery({
    queryKey: ["iam", "users", user.id, "scope"],
    queryFn: () => organisationApi.scopeOf(user.id),
  });
  const canSeeUnits = useCan("core.org.view");
  const { data: units = [] } = useOrgUnits(canSeeUnits);
  const [changing, setChanging] = useState(false);
  return (
    <Section
      title={msg("scope.title")}
      actions={
        canChange &&
        canSeeUnits &&
        scope.data && (
          <Button variant="secondary" size="sm" onClick={() => setChanging(true)}>
            {msg("scope.change")}
          </Button>
        )
      }
    >
      <Card>
        <CardBody>
          <QueryState query={scope}>
            {({ assigned }) =>
              assigned.length === 0 ? (
                <p>{msg("scope.every")}</p>
              ) : (
                <div className="space-y-3">
                  <ul className="flex flex-wrap gap-2">
                    {assigned.map((code) => (
                      <li key={code}>
                        <Badge>{units.find((u) => u.code === code)?.name ?? code}</Badge>
                      </li>
                    ))}
                  </ul>
                  <p className="text-muted text-sm">{msg("scope.under")}</p>
                </div>
              )
            }
          </QueryState>
        </CardBody>
      </Card>
      {changing && scope.data && (
        <ScopeDialog user={user} scope={scope.data} onClose={() => setChanging(false)} />
      )}
    </Section>
  );
}

function ScopeDialog({ user, scope, onClose }: { user: User; scope: UserScope; onClose: () => void }) {
  const units = useOrgUnits();
  const [every, setEvery] = useState(scope.assigned.length === 0);
  const [codes, setCodes] = useState(scope.assigned);
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={msg("scope.of", { name: user.displayName })}
      description={msg("scope.hint")}
      submitLabel={msg("scope.save")}
      disabled={!every && codes.length === 0}
      action={() => organisationApi.setScope(user.id, every ? [] : codes)}
      refresh={[["iam", "users", user.id]]}
      onDone={() => toast.success(msg("party.saved", { name: user.displayName }))}
    >
      <Switch label={msg("scope.every")} checked={every} onCheckedChange={setEvery} />
      {!every && (
        <QueryState query={units}>
          {(all) => (
            <TreeList
              label={msg("scope.title")}
              className="max-h-72 overflow-y-auto rounded-md border border-line p-3"
              nodes={toTree(
                all.filter((u) => u.isActive),
                (u) => u.code,
                (u) => u.parentCode,
              )}
              rowId={(u) => u.code}
            >
              {(unit, above) => {
                const included = above.some((a) => codes.includes(a.code)); // comes with the one above it
                return (
                  <Checkbox
                    className="py-1"
                    label={unit.name}
                    disabled={included}
                    checked={included || codes.includes(unit.code)}
                    onCheckedChange={(on) =>
                      setCodes((c) => (on === true ? [...c, unit.code] : c.filter((x) => x !== unit.code)))
                    }
                  />
                );
              }}
            </TreeList>
          )}
        </QueryState>
      )}
    </ActionDialog>
  );
}
