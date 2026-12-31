"use client";

import { CodedList } from "@/components/coded-list";
import { useOwnWarehouses } from "@/components/inventory/pickers";
import { useCan } from "@/components/workspace/workspace";
import { stockApi } from "@/lib/api/inventory/stock";
import { msg } from "@/lib/i18n/msg";

export default function WarehousesScreen() {
  return (
    <CodedList
      title={msg("menu.inv.warehouses")}
      intro={msg("warehouse.intro")}
      empty={msg("warehouse.empty")}
      addLabel={msg("warehouse.new")}
      saveLabel={msg("warehouse.save")}
      effects={{ off: msg("warehouse.deactivateBody"), on: msg("warehouse.activateBody") }}
      query={useOwnWarehouses()}
      canEdit={useCan("inv.setup.edit")}
      create={stockApi.createWarehouse}
      update={stockApi.updateWarehouse}
      refresh={[["inv"]]}
    />
  );
}
