"use client";

import { CodedList } from "@/components/coded-list";
import { useItemGroups } from "@/components/inventory/pickers";
import { useCan } from "@/components/workspace/workspace";
import { stockApi } from "@/lib/api/inventory/stock";
import { msg } from "@/lib/i18n/msg";

export default function ItemGroupsScreen() {
  return (
    <CodedList
      title={msg("menu.inv.itemGroups")}
      intro={msg("itemGroup.intro")}
      empty={msg("itemGroup.empty")}
      addLabel={msg("itemGroup.new")}
      saveLabel={msg("itemGroup.save")}
      effects={{ off: msg("itemGroup.deactivateBody"), on: msg("itemGroup.activateBody") }}
      query={useItemGroups()}
      canEdit={useCan("inv.setup.edit")}
      create={stockApi.createGroup}
      update={stockApi.updateGroup}
      refresh={[["inv"]]}
    />
  );
}
