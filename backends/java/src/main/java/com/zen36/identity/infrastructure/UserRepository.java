package com.zen36.identity.infrastructure;

import com.zen36.identity.domain.AppUser;
import java.util.Optional;
import java.util.UUID;
import org.springframework.data.jpa.repository.JpaRepository;
import org.springframework.data.jpa.repository.Query;

public interface UserRepository extends JpaRepository<AppUser, UUID> {

    /** By user name or e-mail, already lower-cased (same as FindUserAsync in .NET). */
    @Query("select u from AppUser u where u.userName = :name or u.email = :name")
    Optional<AppUser> findByNameOrEmail(String name);
}
