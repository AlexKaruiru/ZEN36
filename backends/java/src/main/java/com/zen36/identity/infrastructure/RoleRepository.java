package com.zen36.identity.infrastructure;

import com.zen36.identity.domain.Role;
import java.util.UUID;
import org.springframework.data.jpa.repository.JpaRepository;

public interface RoleRepository extends JpaRepository<Role, UUID> { }
