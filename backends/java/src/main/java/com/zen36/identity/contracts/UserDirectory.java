package com.zen36.identity.contracts;

import java.util.List;

/** The users of the system for other modules, same as IUserDirectory in .NET. */
public interface UserDirectory {

    record UserNameInfo(String userName, String displayName) { }

    /** Users who can sign in. Empty when sign-in is by an outside provider. */
    List<UserNameInfo> activeUsers();
}
