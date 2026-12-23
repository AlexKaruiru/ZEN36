package com.zen36.identity.application;

import java.time.OffsetDateTime;
import java.util.List;

/** Same JSON as the .NET auth DTOs. */
public final class AuthDtos {

    private AuthDtos() { }

    public record LoginRequest(String userName, String password) { }

    public record RefreshRequest(String refreshToken) { }

    public record ChangePasswordRequest(String currentPassword, String newPassword) { }

    public record TokenResponse(String accessToken, OffsetDateTime accessTokenExpiresAt, String refreshToken, OffsetDateTime refreshTokenExpiresAt,
                                String tokenType, boolean mustChangePassword) { }

    public record ModuleEntitlementDto(String code, String name) { }

    public record MeDto(String userName, String displayName, String email, boolean mustChangePassword, List<String> permissions,
                        List<ModuleEntitlementDto> modules, List<String> orgUnits, boolean branches) { }
}
