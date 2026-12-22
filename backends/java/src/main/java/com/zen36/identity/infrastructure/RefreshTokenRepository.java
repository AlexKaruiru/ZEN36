package com.zen36.identity.infrastructure;

import com.zen36.identity.domain.RefreshToken;
import java.time.OffsetDateTime;
import java.util.List;
import java.util.Optional;
import java.util.UUID;
import org.springframework.data.jpa.repository.JpaRepository;
import org.springframework.data.jpa.repository.Query;

public interface RefreshTokenRepository extends JpaRepository<RefreshToken, UUID> {

    Optional<RefreshToken> findByTokenHash(String tokenHash);

    /** Not revoked yet; the whole family, or every one of the user's when family is null. */
    @Query("select t from RefreshToken t where t.userId = :userId and t.revokedAt is null and (:familyId is null or t.familyId = :familyId)")
    List<RefreshToken> active(UUID userId, UUID familyId);

    @Query("select min(t.createdAt) from RefreshToken t where t.familyId = :familyId")
    OffsetDateTime familyStartedAt(UUID familyId);
}
