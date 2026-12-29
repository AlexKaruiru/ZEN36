package com.zen36.fixedassets.application;


import com.zen36.fixedassets.domain.*;
import com.zen36.infrastructure.modularity.ModuleParts;
import com.zen36.infrastructure.notifications.ApprovalNotice;
import com.zen36.infrastructure.settings.Live;
import com.zen36.infrastructure.settings.SettingDefinition;
import com.zen36.infrastructure.settings.SettingOverrides;
import java.util.List;
import java.util.stream.Stream;
import org.springframework.context.annotation.Bean;
import org.springframework.context.annotation.Configuration;
import org.springframework.core.env.Environment;

/** What fixed assets add to settings, notifications and the waiting list; the same as FixedAssetsModule in .NET. */
@Configuration(proxyBeanMethods = false)
class FixedAssetsParts implements ModuleParts {

    @Bean
    static Live<FixedAssetsOptions> liveFixedAssetsOptions(Environment environment, SettingOverrides overrides) {
        return new Live<>(FixedAssetsOptions.class, "zen36.fixed-assets", environment, overrides);
    }

    @Override
    public String code() { return "fa"; }

    @Override
    public List<SettingDefinition> settings() {
        return Stream.of(FixedAsset.RECORD_TYPE, DepreciationRun.RECORD_TYPE, AssetAdjustment.RECORD_TYPE, AssetDisposal.RECORD_TYPE).map(SettingDefinition::approval).toList();
    }

    @Override
    public List<ApprovalNotice<?>> approvalNotices() {
        return List.of(
            ApprovalNotice.of(FixedAsset.class, "fa.assets.approve", "/fa/assets/:id", FixedAsset.RECORD_TYPE, FixedAsset::getNumber)
                .about(FixedAsset::getName).amount(FixedAsset::getCost, r -> null),
            ApprovalNotice.of(DepreciationRun.class, "fa.depreciation.approve", "/fa/depreciation-runs/:id", DepreciationRun.RECORD_TYPE, DepreciationRun::getNumber)
                .amount(DepreciationRun::getTotal, r -> null),
            ApprovalNotice.of(AssetAdjustment.class, "fa.adjustments.approve", "/fa/adjustments/:id", AssetAdjustment.RECORD_TYPE, AssetAdjustment::getNumber)
                .about(AssetAdjustment::getAssetNumber).amount(AssetAdjustment::getAmount, r -> null),
            ApprovalNotice.of(AssetDisposal.class, "fa.disposals.approve", "/fa/disposals/:id", AssetDisposal.RECORD_TYPE, AssetDisposal::getNumber)
                .about(AssetDisposal::getAssetNumber).amount(AssetDisposal::getProceeds, r -> null));
    }
}
