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

    private final AuthService auth;
    private final OrganisationService organisation;

    SignInUsers(Store store, AuthService auth, OrganisationService organisation) {
        this.store = store;
        this.auth = auth;
        this.organisation = organisation;
    }

    @Override
    @Transactional(readOnly = true)
    public UserRights rightsOf(String userName) {
        var user = store.first(AppUser.class, "select u from AppUser u where lower(u.userName) = lower(?1)", userName.strip());
        return user == null || !user.canSignIn() || auth.isClosed(user) ? UserRights.NONE : new UserRights(auth.permissionsFor(user), organisation.effectiveScope(user.getId()));
    }

    @Override
    @Transactional(readOnly = true)
    public List<UserNameInfo> activeUsers() {
        return store.list(AppUser.class, "select u from AppUser u order by u.userName").stream().filter(AppUser::canSignIn).map(u -> new UserNameInfo(u.getUserName(), u.getDisplayName())).toList();
    }
}
