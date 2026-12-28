"use client";

import { Pipette } from "lucide-react";
import { MenuItem } from "@/components/ui";
import { ScreenLink } from "@/components/workspace/workspace";
import { msg } from "@/lib/i18n/msg";
import { AccountMenu } from "./account-menu";
import { AppearanceMenu } from "./appearance-menu";
import { NotificationBell } from "./notification-bell";

/** Right side of the header. */
export function UserBar({ displayName }: { displayName: string }) {
  return (
    <div className="ml-auto flex items-center gap-1">
      <NotificationBell />
      <AppearanceMenu>
        <MenuItem asChild>
          <ScreenLink href="/settings/appearance">
            <Pipette className="text-muted" aria-hidden />
            {msg("appearance.more")}
          </ScreenLink>
        </MenuItem>
      </AppearanceMenu>
      <AccountMenu displayName={displayName} />
    </div>
  );
}
