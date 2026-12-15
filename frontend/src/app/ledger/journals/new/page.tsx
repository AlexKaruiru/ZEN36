import { ModuleGuard } from "@/components/module-guard";
import { serverApi } from "@/lib/api/server";
import { msg } from "@/lib/i18n/msg";
import { JournalForm } from "./journal-form";

export const dynamic = "force-dynamic";

export default async function NewJournalPage() {
  return (
    <ModuleGuard code="fin">
      <h1 className="mb-4 text-2xl font-semibold">{msg("menu.fin.journals")}</h1>
      <JournalForm accounts={(await serverApi.accounts()).filter((a) => a.isActive)} />
    </ModuleGuard>
  );
}
