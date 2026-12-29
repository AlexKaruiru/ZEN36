package com.zen36.infrastructure.api;

import com.zen36.sharedkernel.Error;
import jakarta.persistence.EntityManager;
import jakarta.validation.ConstraintViolation;
import jakarta.validation.Validator;
import jakarta.validation.constraints.NotNull;
import java.util.ArrayList;
import java.util.List;
import java.util.function.Consumer;
import java.util.stream.Collectors;
import org.springframework.stereotype.Component;
import org.springframework.transaction.PlatformTransactionManager;
import org.springframework.transaction.support.TransactionTemplate;

/**
 * Takes many records in one go, each through the same step as the form for one record, so an import cannot bring in what the form refuses. One
 * transaction: all rows are saved or none. A row may use what a row above it brought in. Same as RowImport in .NET.
 */
@Component
public class RowImport {

    public static final int MAX_ROWS = 2000;

    /** @param checkOnly do everything, report what is wrong, and undo it */
    public record Request<T>(boolean checkOnly, @NotNull List<T> rows) { }

    /** @param row place in the rows sent, from 1 */
    public record Problem(int row, String code, String message) { }

    /** @param saved true only when every row was good and this was not just a check */
    public record Result(boolean saved, int rows, List<Problem> problems) { }

    private final TransactionTemplate transaction;
    private final EntityManager em;
    private final Validator validator;

    public RowImport(PlatformTransactionManager transactions, EntityManager em, Validator validator) {
        transaction = new TransactionTemplate(transactions);
        this.em = em;
        this.validator = validator;
    }

    /** @param create the step for one record; it must look for an existing one itself, because a refusal by the database ends the transaction */
    public <T> Result run(Request<T> request, Consumer<T> create) {
        var rows = request.rows();
        if (rows.isEmpty() || rows.size() > MAX_ROWS) {
            throw Error.validation("import.rows", "Send 1 to " + MAX_ROWS + " rows at a time.").toException();
        }
        var problems = new ArrayList<Problem>();
        transaction.executeWithoutResult(tx -> {
            for (var i = 0; i < rows.size(); i++) {
                var wrong = problem(i + 1, rows.get(i), create);
                if (wrong != null) {
                    problems.add(wrong);
                }
                em.clear(); // or every row would be compared again at each save
            }
            if (request.checkOnly() || !problems.isEmpty()) {
                tx.setRollbackOnly();
            }
        });
        return new Result(!request.checkOnly() && problems.isEmpty(), rows.size(), problems);
    }

    private <T> Problem problem(int number, T row, Consumer<T> create) {
        if (row == null) {
            return new Problem(number, "request.invalid", "The row is empty.");
        }
        var broken = validator.validate(row);
        if (!broken.isEmpty()) {
            return new Problem(number, "request.invalid", broken.stream().map(RowImport::words).sorted().distinct().collect(Collectors.joining(" ")));
        }
        try {
            create.accept(row);
            em.flush();
            return null;
        } catch (Error.DomainException e) {
            return new Problem(number, e.error().code(), e.error().message());
        }
    }

    private static String words(ConstraintViolation<?> v) { return v.getPropertyPath() + ": " + v.getMessage() + (v.getMessage().endsWith(".") ? "" : "."); }
}
