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
 * Sign-in for the Java backend. For now only the development mode of .NET: with zen36.auth.dev-mode=true every API call is
 * signed in as the X-Dev-User header (default zen36.auth.dev-user) with every permission. Real tokens (JWT from the identity
 * module) come with the identity port; until then dev-mode off means every API call is 401.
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
                if (caller == null || caller.userName() == null) {
                    write(response, request, new Error("auth.unauthorized", "Sign in first.", Error.Type.UNAUTHORIZED));
                    return false;
                }

                var needed = method.getMethodAnnotation(RequirePermission.class);
                if (needed == null) {
                    needed = method.getBeanType().getAnnotation(RequirePermission.class);
                }
                if (needed != null && !caller.has(needed.value())) {
                    write(response, request, Error.forbidden("auth.permission_required", "You need the permission " + needed.value() + "."));
                    return false;
                }

                return true;
            }
        });
    }

    private static void write(HttpServletResponse response, HttpServletRequest request, Error error) throws IOException {
        var body = new java.util.LinkedHashMap<String, Object>();
        body.put("type", "about:blank");
        body.put("title", error.type() == Error.Type.FORBIDDEN ? "Forbidden" : "Unauthorized");
        body.put("status", ProblemHandler.status(error.type()));
        body.put("detail", error.message());
        body.put("instance", request.getRequestURI());
        body.put("code", error.code());
        body.put("traceId", CurrentUser.traceId());
        response.setStatus(ProblemHandler.status(error.type()));
        response.setContentType("application/problem+json");
        response.getWriter().write(JsonMapper.shared().writeValueAsString(body));
    }

    /** The public half of the signing key, for anyone checking tokens (same path as .NET). */
    @org.springframework.web.bind.annotation.RestController
    static class Jwks {
        private final TokenService tokens;

        Jwks(TokenService tokens) { this.tokens = tokens; }

        @org.springframework.web.bind.annotation.GetMapping("/.well-known/jwks.json")
        java.util.Map<String, Object> jwks() { return java.util.Map.of("keys", java.util.List.of(tokens.publicJwk())); }
    }

    /**
     * Who is calling: a valid bearer token (name and permission claims, like .NET), else in dev mode the X-Dev-User header
     * with every permission (only when no Authorization header is sent), else nobody.
     */
    @Component
    public static class SignInFilter extends OncePerRequestFilter {
        private final boolean devMode;
        private final String devUser;
        private final TokenService tokens;

        SignInFilter(@Value("${zen36.auth.dev-mode:false}") boolean devMode, @Value("${zen36.auth.dev-user:dev.user}") String devUser, TokenService tokens) {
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
            if (authorization != null && authorization.regionMatches(true, 0, "Bearer ", 0, 7)) {
                var claims = tokens.validate(authorization.substring(7).trim(), java.time.Instant.now());
                if (claims != null) {
                    var permissions = new java.util.HashSet<String>();
                    claims.path("permission").forEach(p -> permissions.add(p.asString()));
                    if (claims.path("permission").isString()) {
                        permissions.add(claims.path("permission").asString());
                    }
                    caller = new CurrentUser.Caller(claims.path("name").asString(), Set.copyOf(permissions), traceId, ip);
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
