package com.zen36.identity.infrastructure;

import com.zen36.identity.domain.UserCredential;
import java.util.UUID;
import org.springframework.data.jpa.repository.JpaRepository;

public interface CredentialRepository extends JpaRepository<UserCredential, UUID> { }
