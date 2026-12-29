package com.zen36.identity.contracts;

import java.util.List;

/** The users of the system for other modules, same as IUserDirectory in .NET. */
public interface UserDirectory {

    record UserNameInfo(String userName, String displayName) { }

    /** Users who can sign in. Empty when sign-in is by an outside provider. */
    List<UserNameInfo> activeUsers();

    /** orgUnits: units the user may see; null = every unit. */
    record UserRights(List<String> permissions, List<String> orgUnits) {
        public static final UserRights NONE = new UserRights(List.of(), List.of());
    }

    /** What a user may do now, for work done in their name later; NONE when they may not sign in any more. */
    UserRights rightsOf(String userName);
}
