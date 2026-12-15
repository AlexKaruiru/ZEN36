import { ModuleGuard } from "@/components/module-guard";
import { serverApi } from "@/lib/api/server";
import { msg } from "@/lib/i18n/msg";

export const dynamic = "force-dynamic";

async function AccountsTable() {
  const accounts = await serverApi.accounts();
  if (accounts.length === 0) return <p className="text-slate-500">{msg("ledger.accounts.empty")}</p>;

  return (
    <table className="w-full max-w-3xl border-collapse overflow-hidden rounded-lg bg-white text-sm shadow-sm">
      <thead className="bg-slate-100 text-left text-slate-600">
        <tr>
          <th className="px-3 py-2">{msg("ledger.col.code")}</th>
          <th className="px-3 py-2">{msg("ledger.col.name")}</th>
          <th className="px-3 py-2">{msg("ledger.col.type")}</th>
          <th className="px-3 py-2">{msg("ledger.col.active")}</th>
        </tr>
      </thead>
      <tbody>
        {accounts.map((a) => (
          <tr key={a.id} className="border-t border-slate-100">
            <td className="px-3 py-2 font-mono">{a.code}</td>
            <td className="px-3 py-2">{a.name}</td>
            <td className="px-3 py-2">{a.type}</td>
            <td className="px-3 py-2">{a.isActive ? msg("common.yes") : msg("common.no")}</td>
          </tr>
        ))}
      </tbody>
    </table>
  );
}

export default function AccountsPage() {
  return (
    <ModuleGuard code="fin">
      <h1 className="mb-4 text-2xl font-semibold">{msg("menu.fin.accounts")}</h1>
      <AccountsTable />
    </ModuleGuard>
  );
}
