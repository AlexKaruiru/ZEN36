package com.zen36.infrastructure.api;

import com.zen36.infrastructure.security.CurrentUser;
import com.zen36.sharedkernel.Error;
import jakarta.servlet.http.HttpServletRequest;
import java.net.URI;
import java.util.Map;
import org.springframework.http.HttpStatus;
import org.springframework.http.MediaType;
import org.springframework.http.ProblemDetail;
import org.springframework.http.ResponseEntity;
import org.springframework.http.converter.HttpMessageNotReadableException;
import org.springframework.web.bind.MethodArgumentNotValidException;
import org.springframework.web.bind.annotation.ExceptionHandler;
import org.springframework.web.bind.annotation.RestControllerAdvice;
import org.springframework.web.method.annotation.MethodArgumentTypeMismatchException;

/** Errors as problem+json with "code" and "traceId", like ApiControllerBase.ToProblem in .NET. */
@RestControllerAdvice
public class ProblemHandler {

    public static int status(Error.Type type) {
        return switch (type) {
            case VALIDATION -> 400;
            case UNAUTHORIZED -> 401;
            case FORBIDDEN -> 403;
            case NOT_FOUND -> 404;
            case CONFLICT -> 409;
            case RULE -> 422;
            case FAILURE -> 500;
        };
    }

    public static ResponseEntity<ProblemDetail> problem(Error error, HttpServletRequest request) {
        var status = status(error.type());
        var problem = ProblemDetail.forStatusAndDetail(HttpStatus.valueOf(status), error.message());
        problem.setTitle(switch (error.type()) {
            case VALIDATION -> "Validation";
            case UNAUTHORIZED -> "Unauthorized";
            case FORBIDDEN -> "Forbidden";
            case NOT_FOUND -> "NotFound";
            case CONFLICT -> "Conflict";
            case RULE -> "Rule";
            case FAILURE -> "Failure";
        });
        problem.setInstance(URI.create(request.getRequestURI()));
        problem.setProperty("code", error.code());
        problem.setProperty("traceId", CurrentUser.traceId());
        if (!error.details().isEmpty()) {
            problem.setProperty("errors", error.details());
        }
        return ResponseEntity.status(status).contentType(MediaType.APPLICATION_PROBLEM_JSON).body(problem);
    }

    @ExceptionHandler(Error.DomainException.class)
    ResponseEntity<ProblemDetail> domain(Error.DomainException e, HttpServletRequest request) {
        return problem(e.error(), request);
    }

    @ExceptionHandler({HttpMessageNotReadableException.class, MethodArgumentTypeMismatchException.class,
        org.springframework.web.bind.MissingServletRequestParameterException.class})
    ResponseEntity<ProblemDetail> unreadable(Exception e, HttpServletRequest request) {
        return problem(new Error("request.invalid", "The request is not valid.", Error.Type.VALIDATION, Map.of("body", new String[] {"Could not read the request."})), request);
    }

    @ExceptionHandler(MethodArgumentNotValidException.class)
    ResponseEntity<ProblemDetail> invalid(MethodArgumentNotValidException e, HttpServletRequest request) {
        var details = new java.util.LinkedHashMap<String, String[]>();
        e.getBindingResult().getFieldErrors().forEach(f -> details.put(f.getField(), new String[] {f.getDefaultMessage()}));
        return problem(new Error("request.invalid", "The request is not valid.", Error.Type.VALIDATION, details), request);
    }
}
