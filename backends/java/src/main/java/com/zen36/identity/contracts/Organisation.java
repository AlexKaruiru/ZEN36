package com.zen36.identity.contracts;

import java.util.List;

/** Organisation units for other modules, same as IOrganisation in .NET. Kind: Company, Branch or Department. */
public interface Organisation {

    record OrgUnitInfo(String code, String name, String kind, String parentCode, boolean isActive) { }

    /** Null when the code is unknown. */
    OrgUnitInfo findUnit(String code);

    List<OrgUnitInfo> listUnits();

    /** The unit and every unit under it (codes); empty when unknown. */
    List<String> withDescendants(String code);
}
