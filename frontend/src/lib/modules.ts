import type { msg } from "./i18n/msg";

type MessageId = Parameters<typeof msg>[0];

export interface MenuItem {
  label: MessageId;
  href: string;
}

/** Frontend side of modules/*.json: which menu items each licensed module adds. */
export const moduleMenus: Record<string, { title: MessageId; items: MenuItem[] }> = {
  fin: {
    title: "module.fin",
    items: [
      { label: "menu.fin.accounts", href: "/ledger/accounts" },
      { label: "menu.fin.journals", href: "/ledger/journals/new" },
    ],
  },
};
