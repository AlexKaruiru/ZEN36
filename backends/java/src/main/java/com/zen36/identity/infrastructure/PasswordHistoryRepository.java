package com.zen36.identity.infrastructure;

import com.zen36.identity.domain.PasswordHistoryEntry;
import java.util.List;
import java.util.UUID;
import org.springframework.data.domain.Limit;
import org.springframework.data.jpa.repository.JpaRepository;

public interface PasswordHistoryRepository extends JpaRepository<PasswordHistoryEntry, UUID> {

    List<PasswordHistoryEntry> findByUserIdOrderByChangedAtDesc(UUID userId, Limit limit);
}
