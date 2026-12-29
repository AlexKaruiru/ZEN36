package com.zen36.infrastructure.persistence;

import java.util.function.Supplier;
import org.springframework.stereotype.Component;
import org.springframework.transaction.PlatformTransactionManager;
import org.springframework.transaction.TransactionDefinition;
import org.springframework.transaction.support.TransactionTemplate;

/**
 * Runs a step that commits by itself, such as posting to the ledger from another module: a refusal then leaves the caller's own work as it is,
 * to be saved with the reason. Give the step an idempotency key: the caller may fail after it.
 */
@Component
public class OwnTransaction {

    private final TransactionTemplate template;

    public OwnTransaction(PlatformTransactionManager transactions) {
        template = new TransactionTemplate(transactions);
        template.setPropagationBehavior(TransactionDefinition.PROPAGATION_REQUIRES_NEW);
    }

    public <T> T run(Supplier<T> step) { return template.execute(t -> step.get()); }
}
