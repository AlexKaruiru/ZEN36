"use client";

import { ChangePasswordForm } from "@/components/session/sign-in-form";
import { Card, CardBody, PageHeader, toast } from "@/components/ui";
import { useScreenTab } from "@/components/workspace/workspace";
import { msg } from "@/lib/i18n/msg";

export default function PasswordScreen() {
  const { setUnsaved } = useScreenTab();
  return (
    <>
      <PageHeader title={msg("password.title")} description={msg("password.intro")} />
      <Card className="max-w-md">
        <CardBody>
          <ChangePasswordForm
            onDone={() => {
              setUnsaved(false);
              toast.success(msg("password.changed"));
            }}
          />
        </CardBody>
      </Card>
    </>
  );
}
