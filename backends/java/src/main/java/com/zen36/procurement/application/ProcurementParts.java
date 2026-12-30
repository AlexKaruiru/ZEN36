package com.zen36.procurement.application;

import static com.zen36.sharedkernel.Checks.code;

import com.zen36.infrastructure.modularity.ModuleParts;
import com.zen36.infrastructure.notifications.ApprovalNotice;
import com.zen36.infrastructure.notifications.PartyNames;
import com.zen36.infrastructure.settings.Live;
import com.zen36.infrastructure.settings.SettingDefinition;
import com.zen36.infrastructure.settings.SettingOverrides;
import com.zen36.procurement.domain.GoodsReceipt;
import com.zen36.procurement.domain.LandedCost;
import com.zen36.procurement.domain.PurchaseOrder;
import com.zen36.procurement.domain.PurchaseReturn;
import java.util.List;
import org.springframework.context.annotation.Bean;
import org.springframework.context.annotation.Configuration;
import org.springframework.core.env.Environment;

/** What procurement adds to settings, notifications and the waiting list; the same as ProcurementModule in .NET. */
@Configuration(proxyBeanMethods = false)
class ProcurementParts implements ModuleParts {

    @Bean
    static Live<ProcurementOptions> liveProcurementOptions(Environment environment, SettingOverrides overrides) {
        return new Live<>(ProcurementOptions.class, "zen36.procurement", environment, overrides);
    }

    @Override
    public String code() { return "proc"; }

    @Override
    public List<SettingDefinition> settings() {
        return List.of(SettingDefinition.approval(PurchaseOrder.RECORD_TYPE), SettingDefinition.approval(GoodsReceipt.RECORD_TYPE), SettingDefinition.approval(PurchaseReturn.RECORD_TYPE),
            SettingDefinition.approval(LandedCost.RECORD_TYPE), SettingDefinition.account("Procurement:GoodsReceivedNotInvoicedAccountCode", "Liability"),
            SettingDefinition.account("Procurement:LandedCostAccountCode", "Liability"), SettingDefinition.account("Procurement:SoldGoodsCostAccountCode", "Expense"));
    }

    @Override
    public List<ApprovalNotice<?>> approvalNotices() {
        return List.of(
            ApprovalNotice.of(PurchaseOrder.class, "proc.orders.approve", "/proc/purchase-orders/:id", PurchaseOrder.RECORD_TYPE, PurchaseOrder::getNumber)
                .about(PurchaseOrder::getSupplierName).amount(PurchaseOrder::getNetTotal, PurchaseOrder::getCurrencyCode),
            ApprovalNotice.of(GoodsReceipt.class, "proc.receipts.approve", "/proc/goods-receipts/:id", GoodsReceipt.RECORD_TYPE, GoodsReceipt::getNumber)
                .about(GoodsReceipt::getOrderNumber),
            ApprovalNotice.of(PurchaseReturn.class, "proc.receipts.approve", "/proc/returns/:id", PurchaseReturn.RECORD_TYPE, PurchaseReturn::getNumber)
                .about(PartyNames.SUPPLIER, PurchaseReturn::getSupplierCode),
            ApprovalNotice.of(LandedCost.class, "proc.receipts.approve", "/proc/landed-costs/:id", LandedCost.RECORD_TYPE, LandedCost::getNumber)
                .about(c -> c.getReference() == null ? c.getWarehouseCode() : c.getReference()));
    }
}
