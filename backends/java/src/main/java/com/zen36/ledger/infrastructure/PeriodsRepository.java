package com.zen36.ledger.infrastructure;

import com.zen36.ledger.domain.Account;
import com.zen36.ledger.domain.FiscalPeriod;
import com.zen36.ledger.domain.JournalEntry;
import jakarta.persistence.LockModeType;
import java.time.LocalDate;
import java.util.Collection;
import java.util.List;
import java.util.Optional;
import java.util.UUID;
import org.springframework.data.jpa.repository.JpaRepository;
import org.springframework.data.jpa.repository.Lock;
import org.springframework.data.jpa.repository.Query;

/** Spring Data repository for the ledger tables (same queries as EfLedgerRepositories). */
public interface PeriodsRepository extends JpaRepository<FiscalPeriod, UUID> {
    List<FiscalPeriod> findAllByOrderByStartDateAsc();

    boolean existsByCode(String code);

    Optional<FiscalPeriod> findFirstByStartDateLessThanEqualAndEndDateGreaterThanEqualOrderByStartDateAsc(LocalDate end, LocalDate start);

    @Lock(LockModeType.PESSIMISTIC_WRITE)
    @Query("select p from FiscalPeriod p where p.id = :id")
    Optional<FiscalPeriod> findForUpdate(UUID id);
}
