package com.zen36.infrastructure.security;

import com.zen36.infrastructure.api.ProblemHandler;
import com.zen36.sharedkernel.Error;
import jakarta.servlet.FilterChain;
import jakarta.servlet.ServletException;
import jakarta.servlet.http.HttpServletRequest;
import jakarta.servlet.http.HttpServletResponse;
import java.io.IOException;
import java.util.Set;
import java.util.UUID;
import org.springframework.beans.factory.annotation.Value;
import org.springframework.context.annotation.Configuration;
import org.springframework.stereotype.Component;
import org.springframework.web.filter.OncePerRequestFilter;
import org.springframework.web.method.HandlerMethod;
import org.springframework.web.servlet.HandlerInterceptor;
import org.springframework.web.servlet.config.annotation.InterceptorRegistry;
import org.springframework.web.servlet.config.annotation.WebMvcConfigurer;
import tools.jackson.databind.json.JsonMapper;

/**
 * Checks every API call: signed in (unless {@link AllowAnonymous}) and holding the endpoint's {@link RequirePermission}.
 * Who is calling comes from {@link SignInFilter}: a bearer token, or in development (zen36.auth.dev-mode=true) the
 * X-Dev-User header with every permission.
 */
@Configuration(proxyBeanMethods = false)
public class SecurityWeb implements WebMvcConfigurer {

    public static final String DEV_USER_HEADER = "X-Dev-User";

    @Override
    public void addInterceptors(InterceptorRegistry registry) {
        registry.addInterceptor(new HandlerInterceptor() {
            @Override
            public boolean preHandle(HttpServletRequest request, HttpServletResponse response, Object handler) throws IOException {
                if (!(handler instanceof HandlerMethod method) || !request.getRequestURI().startsWith("/api/")) {
                    return true;
                }

                var caller = CurrentUser.get();
                var anonymous = method.hasMethodAnnotation(AllowAnonymous.class) || method.getBeanType().isAnnotationPresent(AllowAnonymous.class);
                if (anonymous) {
                    return true;
                }
                if (request.getAttribute(AppKeySource.HEADER) instanceof AppKeySource.Answer refused) {
                    if (refused.retryAfterSeconds() > 0) {
                        response.setHeader("Retry-After", String.valueOf(refused.retryAfterSeconds()));
                    }
                    write(response, request, refused.status(), "Connected app refused", refused.message(), refused.code());
                    return false;
                }
                if (caller == null || caller.userName() == null) {
                    write(response, request, new Error("auth.unauthorized", "Sign in first.", Error.Type.UNAUTHORIZED));
                    return false;
                }

                var needed = method.getMethodAnnotation(RequirePermission.class);
                if (needed == null) {
                    needed = method.getBeanType().getAnnotation(RequirePermission.class);
                }
                if (needed != null && java.util.Arrays.stream(needed.value()).noneMatch(caller::has)) {
                    write(response, request, Error.forbidden("auth.permission_required", "You need the permission " + String.join(" or ", needed.value()) + "."));
                    return false;
                }

                return true;
            }
        });
    }

    private static void write(HttpServletResponse response, HttpServletRequest request, Error error) throws IOException {
        write(response, request, ProblemHandler.status(error.type()), error.type() == Error.Type.FORBIDDEN ? "Forbidden" : "Unauthorized", error.message(), error.code());
    }

    private static void write(HttpServletResponse response, HttpServletRequest request, int status, String title, String detail, String code) throws IOException {
        var body = new java.util.LinkedHashMap<String, Object>();
        body.put("type", "about:blank");
        body.put("title", title);
        body.put("status", status);
        body.put("detail", detail);
        body.put("instance", request.getRequestURI());
        body.put("code", code);
        body.put("traceId", CurrentUser.traceId());
        response.setStatus(status);
        response.setContentType("application/problem+json");
        response.getWriter().write(JsonMapper.shared().writeValueAsString(body));
    }

    /** The server is up: for whatever watches it (same path as .NET). */
    @org.springframework.web.bind.annotation.RestController
    static class Health {
        @AllowAnonymous
        @org.springframework.web.bind.annotation.GetMapping(value = "/health", produces = "text/plain")
        String health() { return "Healthy"; }
    }

    /** The public half of the signing key, for anyone checking tokens (same path as .NET). */
    @org.springframework.web.bind.annotation.RestController
    static class Jwks {
        private final TokenService tokens;

        Jwks(TokenService tokens) { this.tokens = tokens; }

        @AllowAnonymous
        @org.springframework.web.bind.annotation.GetMapping("/.well-known/jwks.json")
        java.util.Map<String, Object> jwks() { return java.util.Map.of("keys", java.util.List.of(tokens.publicJwk())); }
    }

    /**
     * Who is calling: an outside system by its X-Api-Key (a bad key is never tried as something else), a valid bearer token (name and permission claims, like .NET), else in dev mode the X-Dev-User header
     * with every permission (only when no Authorization header is sent), else nobody.
     */
    @Component
    public static class SignInFilter extends OncePerRequestFilter {
        private final boolean devMode;
        private final String devUser;
        private final TokenService tokens;
        private final org.springframework.beans.factory.ObjectProvider<AppKeySource> apps;

        SignInFilter(@Value("${zen36.auth.dev-mode:false}") boolean devMode, @Value("${zen36.auth.dev-user:dev.user}") String devUser, TokenService tokens,
                     org.springframework.beans.factory.ObjectProvider<AppKeySource> apps) {
            this.apps = apps;
            this.devMode = devMode;
            this.devUser = devUser;
            this.tokens = tokens;
        }

        @Override
        protected void doFilterInternal(HttpServletRequest request, HttpServletResponse response, FilterChain chain) throws ServletException, IOException {
            var traceId = UUID.randomUUID().toString().replace("-", "");
            var ip = request.getRemoteAddr();
            var authorization = request.getHeader("Authorization");
            CurrentUser.Caller caller = null;
            if (request.getHeader(AppKeySource.HEADER) instanceof String key) {
                CurrentUser.set(new CurrentUser.Caller(null, Set.of(), traceId, ip));
                var answer = apps.getObject().check(key.trim(), ip);
                caller = new CurrentUser.Caller(answer.userName(), answer.permissions(), traceId, ip);
                if (answer.userName() == null) {
                    request.setAttribute(AppKeySource.HEADER, answer);
                }
            } else if (authorization != null && authorization.regionMatches(true, 0, "Bearer ", 0, 7)) {
                var claims = tokens.validate(authorization.substring(7).trim(), java.time.Instant.now());
                if (claims != null) {
                    var permissions = new java.util.HashSet<String>();
                    claims.path("permission").forEach(p -> permissions.add(p.asString()));
                    if (claims.path("permission").isString()) {
                        permissions.add(claims.path("permission").asString());
                    }
                    var units = new java.util.ArrayList<String>();
                    claims.path("org_unit").forEach(u -> units.add(u.asString()));
                    if (claims.path("org_unit").isString()) {
                        units.add(claims.path("org_unit").asString());
                    }
                    caller = new CurrentUser.Caller(claims.path("name").asString(), Set.copyOf(permissions), traceId, ip, units.isEmpty() ? null : java.util.List.copyOf(units));
                } else {
                    caller = new CurrentUser.Caller(null, Set.of(), traceId, ip); // a bad token never falls back to the dev user
                }
            } else if (devMode) {
                var header = request.getHeader(DEV_USER_HEADER);
                caller = new CurrentUser.Caller(header == null || header.isBlank() ? devUser : header.trim(), Set.of("*"), traceId, ip);
            } else {
                caller = new CurrentUser.Caller(null, Set.of(), traceId, ip);
            }
            CurrentUser.set(caller);
            try {
                chain.doFilter(request, response);
            } finally {
                CurrentUser.clear();
            }
        }
    }
}
