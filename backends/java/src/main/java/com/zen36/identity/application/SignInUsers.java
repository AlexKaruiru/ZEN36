package com.zen36.identity.application;

import com.zen36.identity.contracts.UserDirectory;
import com.zen36.identity.domain.AppUser;
import com.zen36.infrastructure.persistence.Store;
import java.util.List;
import org.springframework.stereotype.Component;
import org.springframework.transaction.annotation.Transactional;

@Component
class SignInUsers implements UserDirectory {

    private final Store store;

    SignInUsers(Store store) { this.store = store; }

    @Override
    @Transactional(readOnly = true)
    public List<UserNameInfo> activeUsers() {
        return store.list(AppUser.class, "select u from AppUser u order by u.userName").stream().filter(AppUser::canSignIn).map(u -> new UserNameInfo(u.getUserName(), u.getDisplayName())).toList();
    }
}
