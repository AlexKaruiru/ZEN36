"use client";

import { useEffect } from "react";
import { Button, Dialog, toast } from "@/components/ui";
import { useWorkspace } from "@/components/workspace/workspace";
import { sessionApi, setPageUser } from "@/lib/api/client";
import { printing } from "@/lib/documents/document";
import { msg } from "@/lib/i18n/msg";
import { sessionLost, sessionRestored, useLostSession } from "@/lib/session/lost";
import { SignInForm } from "./sign-in-form";

const channel = "zen36-session";
const thisTab = Math.random(); // a page hears its own messages too

/** Tells the other tabs of this browser that the user signed out, so none of them stays open for the next person. */
export function announceSignOut() {
  const to = new BroadcastChannel(channel);
  to.postMessage(thisTab);
  to.close();
}

/**
 * When the session ends, asks for the password over the page: everything typed in the open tabs stays, and the call that
 * was refused goes on by itself. If someone else signed in on this browser, the page must start again as that user.
 */
export function SessionGuard({ userName }: { userName: string }) {
  setPageUser(userName);
  printing.user = userName;
  const lost = useLostSession();
  const { unsaved } = useWorkspace();
  const idle = unsaved.size === 0;

  useEffect(() => {
    const from = new BroadcastChannel(channel);
    // Nothing to lose here: leave too. Otherwise cover the page until this user is back.
    from.onmessage = ({ data }) => {
      if (data === thisTab) return;
      if (idle) window.location.assign("/login");
      else sessionLost("ended");
    };
    return () => from.close();
  }, [idle]);

  // The refused session's cookie may still be here, and with it the sign-in page sends the user straight back.
  const signInAsOther = async () => {
    try {
      await sessionApi.signOut();
      announceSignOut();
      window.location.assign("/login");
    } catch {
      toast.error(msg("backend.down"));
    }
  };

  if (lost === "other_user") {
    return (
      <Dialog
        open
        fixed
        title={msg("session.otherUser")}
        description={msg("session.otherUserBody", { userName })}
        footer={<Button onClick={() => window.location.assign("/")}>{msg("session.reload")}</Button>}
      />
    );
  }
  return (
    <Dialog open={lost === "ended"} fixed title={msg("session.ended")} description={msg("session.endedBody")}>
      <div className="pb-4">
        <SignInForm userName={userName} onDone={sessionRestored} />
        <Button variant="link" className="mt-2 w-full" onClick={signInAsOther}>
          {msg("session.otherAccount")}
        </Button>
      </div>
    </Dialog>
  );
}
