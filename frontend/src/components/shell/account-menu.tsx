"use client";

import { KeyRound, LogOut } from "lucide-react";
import { useState } from "react";
import { announceSignOut } from "@/components/session/session-guard";
import { Button, ConfirmDialog, Menu, MenuItem, MenuSeparator, toast } from "@/components/ui";
import { ScreenLink, useWorkspace } from "@/components/workspace/workspace";
import { sessionApi } from "@/lib/api/client";
import { msg } from "@/lib/i18n/msg";

const initials = (name: string) =>
  name
    .split(/[^\p{L}\p{N}]+/u)
    .filter(Boolean)
    .slice(0, 2)
    .map((part) => part.charAt(0).toUpperCase())
    .join("");

/** Who is signed in, their password, and signing out (which asks first when a tab has unsaved work). */
export function AccountMenu({ displayName }: { displayName: string }) {
  const { userName, unsaved, leaveWithoutAsking } = useWorkspace();
  const [asking, setAsking] = useState(false);
  const [leaving, setLeaving] = useState(false);

  const signOut = async () => {
    setLeaving(true);
    try {
      await sessionApi.signOut();
      announceSignOut();
      leaveWithoutAsking();
      window.location.assign("/login");
    } catch {
      setLeaving(false);
      toast.error(msg("backend.down"));
    }
  };

  return (
    <>
      <Menu
        trigger={
          <Button variant="ghost" size="icon" aria-label={msg("account.menu", { name: displayName })}>
            <span className="flex size-8 items-center justify-center rounded-full bg-primary-soft font-semibold text-on-primary-soft text-xs">
              {initials(displayName)}
            </span>
          </Button>
        }
      >
        <div className="px-2.5 py-1.5">
          <p className="font-medium text-sm">{displayName}</p>
          <p className="text-muted text-xs">{userName}</p>
        </div>
        <MenuSeparator />
        <MenuItem asChild>
          <ScreenLink href="/settings/password">
            <KeyRound className="text-muted" aria-hidden />
            {msg("password.title")}
          </ScreenLink>
        </MenuItem>
        <MenuItem onSelect={() => (unsaved.size > 0 ? setAsking(true) : signOut())} disabled={leaving}>
          <LogOut className="text-muted" aria-hidden />
          {msg("account.signOut")}
        </MenuItem>
      </Menu>
      <ConfirmDialog
        open={asking}
        onOpenChange={setAsking}
        title={msg("account.unsavedTitle")}
        description={msg("account.unsavedBody")}
        confirmLabel={msg("account.signOutAnyway")}
        danger
        loading={leaving}
        onConfirm={signOut}
      />
    </>
  );
}
